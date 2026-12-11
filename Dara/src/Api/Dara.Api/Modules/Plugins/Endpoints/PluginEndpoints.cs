using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Api.Modules.Plugins.Mapping;
using Dara.Api.Modules.Plugins.Uploads;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;
using Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangePlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.UploadRelease;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Dara.Api.Modules.Plugins.Endpoints;

// plugins and their releases; a plugin and a release come as a form with a .dll (PluginFormFields), which a request with
// the panel cookie sends only with an antiforgery token. The owner of a plugin is the account of the caller
public static class PluginEndpoints
{
    public static IEndpointRouteBuilder MapPluginEndpoints(this IEndpointRouteBuilder app)
    {
        var plugins = app.MapGroup(PluginRoutes.Prefix);
        var upload = app.ServiceProvider.GetRequiredService<IOptions<PluginUploadOptions>>().Value;
        var requestLimit = upload.MaxUploadBytes + 1024 * 1024;

        plugins.MapGet("", GetPluginsAsync);
        plugins.MapPost("", AddPluginAsync)
            .DisableAntiforgery()
            .AddEndpointFilter<PanelAntiforgeryFilter>()
            .WithMetadata(new RequestSizeLimitAttribute(requestLimit))
            .WithFormOptions(multipartBodyLengthLimit: requestLimit);
        plugins.MapGet(PluginRoutes.PluginTemplate, GetPluginAsync)
            .RequirePermission(PluginsAuth.Plugin, PluginsAuth.Permissions.GetPlugin, "pluginId");
        plugins.MapPatch(PluginRoutes.PluginTemplate, ChangePluginAsync)
            .RequirePermission(PluginsAuth.Plugin, PluginsAuth.Permissions.ChangePlugin, "pluginId");
        plugins.MapDelete(PluginRoutes.PluginTemplate, RemovePluginAsync)
            .RequirePermission(PluginsAuth.Plugin, PluginsAuth.Permissions.RemovePlugin, "pluginId");
        plugins.MapPost(PluginRoutes.ReleasesTemplate, UploadReleaseAsync)
            .RequirePermission(PluginsAuth.Plugin, PluginsAuth.Permissions.PublishPluginRelease, "pluginId")
            .DisableAntiforgery()
            .AddEndpointFilter<PanelAntiforgeryFilter>()
            .WithMetadata(new RequestSizeLimitAttribute(requestLimit))
            .WithFormOptions(multipartBodyLengthLimit: requestLimit);
        plugins.MapPut(PluginRoutes.DocumentationTemplate, ChangeDocumentationAsync)
            .RequirePermission(PluginsAuth.Plugin, PluginsAuth.Permissions.ChangePluginDocumentation, "pluginId");

        return app;
    }

    // installable: the plugins the acting client may install, each with IsInstalled, none for a client that cannot have
    // plugins. Looking at the plugins of a server (the default one without serverId) queues a scan of its files when the
    // last one is old enough; the answer does not wait for it
    private static async Task<Results<Ok<ListResponse<PluginSummaryResponse>>, ProblemHttpResult>> GetPluginsAsync(Guid? serverId,
        bool? installable, ActingClient acting, PermissionChecker checker, IAuthorizationModule authorization, IPluginsModule plugins,
        CancellationToken cancellationToken)
    {
        if (serverId is { } id
            && await checker.CheckAsync(acting, PluginsAuth.StorageServer, PluginsAuth.Permissions.GetStorageServer, id, cancellationToken) is { } problem)
            return problem;

        await plugins.ExecuteCommandAsync(new RequestStorageServerScanCommand(serverId));

        var ids = await authorization.ExecuteQueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(
            new LookupResourcesQuery(acting.ClientId, PluginsAuth.Plugin, PluginsAuth.Permissions.GetPlugin));
        var list = await plugins.ExecuteQueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(
            new GetPluginsQuery(ids.ToList(), serverId, installable == true ? acting.ClientId : null));

        return TypedResults.Ok(new ListResponse<PluginSummaryResponse>(list.Select(p => p.ToResponse()).ToList()));
    }

    // without serverId the plugin goes to the default server, which takes plugins from every account (no check); a file
    // the module cannot read 400 plugin_rejected with the problems, a name taken on the server 409, a file above the
    // limit 413
    private static async Task<Results<Created<CreatedResponse>, ProblemHttpResult>> AddPluginAsync(HttpRequest request, ActingClient acting,
        PermissionChecker checker, AssemblyUploadReader reader, IPluginsModule plugins, CancellationToken cancellationToken)
    {
        var upload = await reader.ReadAsync(request, cancellationToken);
        if (upload.Problem is not null)
            return upload.Problem;

        Guid? serverId = null;
        var serverText = upload.Form![PluginFormFields.ServerId].ToString();
        if (!string.IsNullOrWhiteSpace(serverText))
        {
            if (!Guid.TryParse(serverText, out var id))
                return ApiProblems.BadRequest(CommonErrorCodes.InvalidObjectId, $"the field '{PluginFormFields.ServerId}' is not a guid");

            if (await checker.CheckAsync(acting, PluginsAuth.StorageServer, PluginsAuth.Permissions.StorePlugin, id, cancellationToken) is { } problem)
                return problem;

            serverId = id;
        }

        var description = upload.Form[PluginFormFields.Description].ToString();
        var pluginId = await plugins.ExecuteCommandAsync<AddPluginCommand, Guid>(new AddPluginCommand(serverId, acting.UserId,
            upload.Form[PluginFormFields.Name].ToString(), string.IsNullOrWhiteSpace(description) ? null : description, upload.Assembly,
            upload.Documentation is null ? null : ToDocumentation(upload.Documentation.Methods)));

        return TypedResults.Created(PluginRoutes.Plugin(pluginId), new CreatedResponse(pluginId));
    }

    // the releases (date, hash) and the methods of the current release with its documentation; a removed plugin 404
    private static async Task<Ok<PluginDetailsResponse>> GetPluginAsync(Guid pluginId, IPluginsModule plugins)
    {
        var plugin = await plugins.ExecuteQueryAsync<GetPluginQuery, PluginDetailsDto>(new GetPluginQuery(pluginId));
        return TypedResults.Ok(plugin.ToResponse());
    }

    // null leaves the field as it is, an empty description removes it
    private static async Task<NoContent> ChangePluginAsync(Guid pluginId, ChangePluginRequest request, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new ChangePluginCommand(pluginId, request.Name, request.Description));
        return TypedResults.NoContent();
    }

    // removed softly: the installations go with it and their clients get a signal
    private static async Task<NoContent> RemovePluginAsync(Guid pluginId, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new RemovePluginCommand(pluginId));
        return TypedResults.NoContent();
    }

    // without documentation the release gets a copy of the previous one; the same file again 409 release_exists. One release
    // has no route, so Location is the plugin
    private static async Task<Results<Created<CreatedResponse>, ProblemHttpResult>> UploadReleaseAsync(Guid pluginId, HttpRequest request,
        AssemblyUploadReader reader, IPluginsModule plugins, CancellationToken cancellationToken)
    {
        var upload = await reader.ReadAsync(request, cancellationToken);
        if (upload.Problem is not null)
            return upload.Problem;

        var releaseId = await plugins.ExecuteCommandAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, upload.Assembly,
            upload.Documentation is null ? null : ToDocumentation(upload.Documentation.Methods)));

        return TypedResults.Created(PluginRoutes.Plugin(pluginId), new CreatedResponse(releaseId));
    }

    // the whole documentation of the current release, a method that is not here loses its description
    private static async Task<NoContent> ChangeDocumentationAsync(Guid pluginId, ChangeDocumentationRequest request, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new ChangeDocumentationCommand(pluginId, ToDocumentation(request.Methods)));
        return TypedResults.NoContent();
    }

    // json may leave out a list or a text the contract does not allow to be null; the module gets empty ones instead
    private static List<MethodDocumentation> ToDocumentation(IReadOnlyList<MethodDocumentationRequest>? methods)
    {
        return (methods ?? []).Select(m => new MethodDocumentation(m.MethodKey ?? "", m.Description ?? "",
                (m.Parameters ?? []).Select(p => new ParameterDocumentation(p.ParameterName ?? "", p.Description ?? "", p.IsConfigurable, p.IsHidden))
                .ToList()))
            .ToList();
    }
}

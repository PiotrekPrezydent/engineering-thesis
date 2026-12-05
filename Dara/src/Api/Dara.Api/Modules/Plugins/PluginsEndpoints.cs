using System.Security.Claims;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Api.Common.Errors;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Modules.Plugins.Application.Collections.GetCollections;
using Dara.Modules.Plugins.Application.Collections.SubscribeCollection;
using Dara.Modules.Plugins.Application.Collections.UnsubscribeCollection;
using Dara.Modules.Plugins.Application.Installations.ConfirmInstallation;
using Dara.Modules.Plugins.Application.Installations.DisableInstallation;
using Dara.Modules.Plugins.Application.Installations.DisableInstallationFunction;
using Dara.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Modules.Plugins.Application.Installations.GetAvailablePlugins;
using Dara.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Modules.Plugins.Application.Installations.DownloadReleaseFile;
using Dara.Modules.Plugins.Application.Installations.InstallPlugin;
using Dara.Modules.Plugins.Application.Installations.ReportInstallationFailure;
using Dara.Modules.Plugins.Application.Installations.ResetInstallationVariable;
using Dara.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;
using Dara.Modules.Plugins.Application.Installations.SetInstallationVariable;
using Dara.Modules.Plugins.Application.Installations.UninstallPlugin;
using Dara.Modules.Plugins.Application.Installations.UpdateInstallation;
using Dara.Modules.Plugins.Application.Plugins.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.BindParameter;
using Dara.Modules.Plugins.Application.Plugins.ChangePluginDetails;
using Dara.Modules.Plugins.Application.Plugins.DefineVariable;
using Dara.Modules.Plugins.Application.Plugins.DescribeFunction;
using Dara.Modules.Plugins.Application.Plugins.DescribeParameter;
using Dara.Modules.Plugins.Application.Plugins.GetCollectionPlugins;
using Dara.Modules.Plugins.Application.Plugins.GetPlugin;
using Dara.Modules.Plugins.Application.Plugins.RemovePlugin;
using Dara.Modules.Plugins.Application.Plugins.RemoveVariable;
using Dara.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;
using Dara.Modules.Plugins.Application.Plugins.UnbindParameter;
using Dara.Modules.Plugins.Application.Plugins.UploadRelease;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Types;
using Dara.Contracts.Auth;
using Dara.Contracts.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModuleClientPlugin = Dara.Modules.Plugins.Application.Installations.GetClientPlugins.ClientPluginDto;

namespace Dara.Api.Modules.Plugins;

// the panel manages collections, plugins and releases of the account and the installations on its clients (panel
// cookie); the client device reads its plugins, downloads a file by hash and confirms it (client token). Uploads are
// forms, so they need the antiforgery token of the panel. A change of a plugin or adding one to a collection needs a
// permission on it: the account that created a collection owns it, the account that added a plugin owns the plugin
public static class PluginsEndpoints
{
    // a change of an installation can meet another one saved first: the device confirms while the panel switches a
    // function on, or a cascade republishes the installation
    private const int MaxInstallationAttempts = 5;

    public static IEndpointRouteBuilder MapPluginsEndpoints(this IEndpointRouteBuilder app)
    {
        MapCollections(app);
        MapPlugins(app);
        MapClientInstallations(app);
        MapInstallations(app);
        MapClientDevice(app);

        return app;
    }

    private static void MapCollections(IEndpointRouteBuilder app)
    {
        var collections = app.MapGroup(PluginRoutes.Collections)
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>()
            .AddEndpointFilter<PluginFileProblems>();

        collections.MapGet("/", async (ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            var list = await plugins.ExecuteQueryAsync<GetCollectionsQuery, IReadOnlyList<CollectionDto>>(new GetCollectionsQuery(user.UserId()));
            return TypedResults.Ok(list.Select(c => c.ToResponse()).ToList());
        });

        collections.MapPost("/", async (CreateCollectionRequest request, ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            var id = await plugins.ExecuteCommandAsync<CreateCollectionCommand, Guid>(new CreateCollectionCommand(user.UserId(), request.Name, request.Description));
            return TypedResults.Created(PluginRoutes.Collection(id), new CreatedResponse(id));
        });

        collections.MapPost("/{collectionId:guid}/subscribe", async (Guid collectionId, ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new SubscribeCollectionCommand(user.UserId(), collectionId));
            return TypedResults.NoContent();
        });

        collections.MapPost("/{collectionId:guid}/unsubscribe", async (Guid collectionId, ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new UnsubscribeCollectionCommand(user.UserId(), collectionId));
            return TypedResults.NoContent();
        });

        collections.MapGet("/{collectionId:guid}/plugins", async (Guid collectionId, [FromServices] IPluginsModule plugins) =>
        {
            var list = await plugins.ExecuteQueryAsync<GetCollectionPluginsQuery, IReadOnlyList<PluginSummaryDto>>(new GetCollectionPluginsQuery(collectionId));
            return TypedResults.Ok(list.Select(p => p.ToResponse()).ToList());
        });

        collections.MapPost("/{collectionId:guid}/plugins", async (Guid collectionId, [FromForm] string name, IFormFile file, ClaimsPrincipal user, [FromServices] IPluginsModule plugins,
            [FromServices] IOptions<PluginUploadOptions> upload) =>
        {
            if (file.Length > upload.Value.Limit)
                return PluginUploadOptions.TooLarge(upload.Value.Limit);

            try
            {
                var id = await plugins.ExecuteCommandAsync<AddPluginCommand, Guid>(new AddPluginCommand(collectionId, name, await ReadAsync(file), user.UserId()));
                return (IResult)TypedResults.Created(PluginRoutes.Plugin(id), new CreatedResponse(id));
            }
            catch (PluginAssemblyRejectedException exception)
            {
                return PluginsProblems.Rejected(exception);
            }
        }).RequirePermission(PluginCollectionPermission.AddPlugin, "collectionId");
    }

    private static void MapPlugins(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(PluginRoutes.Account)
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>()
            .AddEndpointFilter<PluginFileProblems>();

        group.MapGet("/{pluginId:guid}", async (Guid pluginId, [FromServices] IPluginsModule plugins) =>
            TypedResults.Ok((await plugins.ExecuteQueryAsync<GetPluginQuery, PluginDetailsDto>(new GetPluginQuery(pluginId))).ToResponse()));

        group.MapPut("/{pluginId:guid}", async (Guid pluginId, ChangePluginDetailsRequest request, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new ChangePluginDetailsCommand(pluginId, request.Name, request.Description));
            return TypedResults.NoContent();
        }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapDelete("/{pluginId:guid}", async (Guid pluginId, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new RemovePluginCommand(pluginId));
            return TypedResults.NoContent();
        }).RequirePermission(PluginPermission.Remove, "pluginId");

        group.MapPost("/{pluginId:guid}/releases", async (Guid pluginId, IFormFile file, [FromServices] IPluginsModule plugins,
            [FromServices] IOptions<PluginUploadOptions> upload) =>
        {
            if (file.Length > upload.Value.Limit)
                return PluginUploadOptions.TooLarge(upload.Value.Limit);

            try
            {
                var id = await plugins.ExecuteCommandAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, await ReadAsync(file)));
                return (IResult)TypedResults.Created(PluginRoutes.Plugin(pluginId), new CreatedResponse(id));
            }
            catch (PluginAssemblyRejectedException exception)
            {
                return PluginsProblems.Rejected(exception);
            }
        }).RequirePermission(PluginPermission.Release, "pluginId");

        group.MapPut("/{pluginId:guid}/auto-update", async (Guid pluginId, AutoUpdateRequest request, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new SetPluginAutoUpdatePolicyCommand(pluginId, request.Enabled));
            return TypedResults.NoContent();
        }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapPut("/{pluginId:guid}/functions/{functionName}/description",
            async (Guid pluginId, string functionName, DescriptionRequest request, [FromServices] IPluginsModule plugins) =>
            {
                await plugins.ExecuteCommandAsync(new DescribeFunctionCommand(pluginId, functionName, request.Description));
                return TypedResults.NoContent();
            }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapPut("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/description",
            async (Guid pluginId, string functionName, string parameterName, DescriptionRequest request, [FromServices] IPluginsModule plugins) =>
            {
                await plugins.ExecuteCommandAsync(new DescribeParameterCommand(pluginId, functionName, parameterName, request.Description));
                return TypedResults.NoContent();
            }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapPut("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/binding",
            async (Guid pluginId, string functionName, string parameterName, BindParameterRequest request, [FromServices] IPluginsModule plugins) =>
            {
                if (!Enum.TryParse<BindingMode>(request.Mode, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
                    return PluginsProblems.BadRequest($"Binding mode \"{request.Mode}\" is not one of: {string.Join(", ", Enum.GetNames<BindingMode>())}");

                await plugins.ExecuteCommandAsync(new BindParameterCommand(pluginId, functionName, parameterName, request.VariableId, mode));
                return TypedResults.NoContent();
            }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapDelete("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/binding",
            async (Guid pluginId, string functionName, string parameterName, [FromServices] IPluginsModule plugins) =>
            {
                await plugins.ExecuteCommandAsync(new UnbindParameterCommand(pluginId, functionName, parameterName));
                return TypedResults.NoContent();
            }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapPost("/{pluginId:guid}/variables", async (Guid pluginId, DefineVariableRequest request, [FromServices] IPluginsModule plugins) =>
        {
            var type = SimpleType(request.Kind, request.IsNullable);
            if (type is null)
                return PluginsProblems.BadRequest($"Variable kind \"{request.Kind}\" is not one of: string, integer, number, boolean");

            var id = await plugins.ExecuteCommandAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, request.Key, type, request.DefaultJson));
            return (IResult)TypedResults.Created(PluginRoutes.Variable(pluginId, id), new CreatedResponse(id));
        }).RequirePermission(PluginPermission.Edit, "pluginId");

        group.MapDelete("/{pluginId:guid}/variables/{variableId:guid}", async (Guid pluginId, Guid variableId, [FromServices] IPluginsModule plugins) =>
        {
            await plugins.ExecuteCommandAsync(new RemoveVariableCommand(pluginId, variableId));
            return TypedResults.NoContent();
        }).RequirePermission(PluginPermission.Edit, "pluginId");
    }

    // plugins of a client of the account: what is installed, what could be, install and uninstall
    private static void MapClientInstallations(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AuthRoutes.AccountClientsGroup + "/{clientId:guid}/plugins")
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>();

        group.MapGet("/", async (Guid clientId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins) =>
        {
            var client = await acting.FromPanelAsync(user, clientId);
            var list = await plugins.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(client.ClientId));
            return TypedResults.Ok(list.Select(i => i.ToResponse()).ToList());
        });

        group.MapGet("/available", async (Guid clientId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins) =>
        {
            var client = await acting.FromPanelAsync(user, clientId);
            var list = await plugins.ExecuteQueryAsync<GetAvailablePluginsQuery, IReadOnlyList<AvailablePluginDto>>(new GetAvailablePluginsQuery(client.ClientId));
            return TypedResults.Ok(list.Select(p => p.ToResponse()).ToList());
        });

        group.MapPost("/", async (Guid clientId, InstallPluginRequest request, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
            [FromServices] IPluginsModule plugins) =>
        {
            var client = await acting.FromPanelAsync(user, clientId);
            var id = await plugins.ExecuteCommandAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(client.ClientId, request.PluginId));
            return TypedResults.Created(PluginRoutes.Installation(clientId, id), new CreatedResponse(id));
        });

        group.MapDelete("/{pluginId:guid}", async (Guid clientId, Guid pluginId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
            [FromServices] IPluginsModule plugins) =>
        {
            var client = await acting.FromPanelAsync(user, clientId);
            await plugins.ExecuteCommandAsync(new UninstallPluginCommand(client.ClientId, pluginId));
            return TypedResults.NoContent();
        });
    }

    // the commands of an installation take no client id, so every handler first checks the installation is on this client
    private static void MapInstallations(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AuthRoutes.AccountClientsGroup + "/{clientId:guid}/installations/{installationId:guid}")
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>();

        group.MapPost("/enable", (Guid clientId, Guid installationId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
            [FromServices] IServiceScopeFactory scopes) =>
            RunAsync(acting, plugins, scopes, user, clientId, installationId, new EnableInstallationCommand(installationId)));

        group.MapPost("/disable", (Guid clientId, Guid installationId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
            [FromServices] IServiceScopeFactory scopes) =>
            RunAsync(acting, plugins, scopes, user, clientId, installationId, new DisableInstallationCommand(installationId)));

        group.MapPost("/functions/{functionName}/enable",
            (Guid clientId, Guid installationId, string functionName, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
                [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new EnableInstallationFunctionCommand(installationId, functionName)));

        group.MapPost("/functions/{functionName}/disable",
            (Guid clientId, Guid installationId, string functionName, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
                [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new DisableInstallationFunctionCommand(installationId, functionName)));

        group.MapPut("/variables/{variableId:guid}",
            (Guid clientId, Guid installationId, Guid variableId, VariableValueRequest request, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
                [FromServices] IPluginsModule plugins, [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new SetInstallationVariableCommand(installationId, variableId, request.ValueJson)));

        group.MapDelete("/variables/{variableId:guid}",
            (Guid clientId, Guid installationId, Guid variableId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
                [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new ResetInstallationVariableCommand(installationId, variableId)));

        group.MapPut("/auto-update",
            (Guid clientId, Guid installationId, AutoUpdateRequest request, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
                [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new SetInstallationAutoUpdateCommand(installationId, request.Enabled)));

        group.MapPost("/update",
            (Guid clientId, Guid installationId, UpdateInstallationRequest request, ClaimsPrincipal user, [FromServices] ActingClientResolver acting, [FromServices] IPluginsModule plugins,
                [FromServices] IServiceScopeFactory scopes) =>
                RunAsync(acting, plugins, scopes, user, clientId, installationId, new UpdateInstallationCommand(installationId, request.ReleaseId)));
    }

    // the client device reads its plugins, downloads the file of its target release and confirms or reports a failure
    private static void MapClientDevice(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(PluginRoutes.CurrentClientPlugins)
            .RequireAuthorization(AuthPolicies.Client)
            .AddEndpointFilter<DomainProblems>()
            .AddEndpointFilter<PluginFileProblems>();

        group.MapGet("/", async (ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            var list = await plugins.ExecuteQueryAsync<GetClientPluginsQuery, IReadOnlyList<ModuleClientPlugin>>(new GetClientPluginsQuery(user.ClientId()));
            return TypedResults.Ok(list.Select(p => p.ToContract()).ToList());
        });

        group.MapGet("/files/{hash}", async (string hash, ClaimsPrincipal user, [FromServices] IPluginsModule plugins) =>
        {
            // the bytes come from the file storage server of the release and are checked against its hash first
            var file = await plugins.ExecuteCommandAsync<DownloadReleaseFileCommand, byte[]?>(new DownloadReleaseFileCommand(user.ClientId(), hash));
            return file is null ? DomainProblems.NotFound($"Plugin file {hash} was not found") : TypedResults.File(file, "application/octet-stream");
        });

        group.MapPost("/installations/{installationId:guid}/confirm", async (Guid installationId, ConfirmInstalledRequest request, ClaimsPrincipal user,
            [FromServices] IServiceScopeFactory scopes) =>
        {
            await ExecuteOnInstallationAsync(scopes, new ConfirmInstallationCommand(user.ClientId(), installationId, request.ReleaseId, request.Hash));
            return TypedResults.NoContent();
        });

        group.MapPost("/installations/{installationId:guid}/failure", async (Guid installationId, ReportFailureRequest request, ClaimsPrincipal user,
            [FromServices] IServiceScopeFactory scopes) =>
        {
            await ExecuteOnInstallationAsync(scopes, new ReportInstallationFailureCommand(user.ClientId(), installationId, request.ReleaseId, request.Reason));
            return TypedResults.NoContent();
        });
    }

    private static async Task<IResult> RunAsync<TCommand>(ActingClientResolver acting, IPluginsModule plugins, IServiceScopeFactory scopes, ClaimsPrincipal user,
        Guid clientId, Guid installationId, TCommand command) where TCommand : ICommand
    {
        var client = await acting.FromPanelAsync(user, clientId);
        var installations = await plugins.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(client.ClientId));
        if (installations.All(i => i.Id != installationId))
            throw new EntityNotFoundException("PluginInstallation", installationId);

        await ExecuteOnInstallationAsync(scopes, command);
        return TypedResults.NoContent();
    }

    // each attempt reads the installation again in a scope of its own, a failed save leaves its scope with a stale copy
    private static async Task ExecuteOnInstallationAsync<TCommand>(IServiceScopeFactory scopes, TCommand command) where TCommand : ICommand
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IPluginsModule>().ExecuteCommandAsync(command);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxInstallationAttempts)
            {
                // the other change was saved first, the next attempt sees it
            }
        }
    }

    private static async Task<byte[]> ReadAsync(IFormFile file)
    {
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }

    // null for a kind that is not a simple type of a variable
    private static TypeDescription? SimpleType(string kind, bool isNullable)
    {
        return kind.ToLowerInvariant() switch
        {
            "string" => new StringType { IsNullable = isNullable },
            "integer" => new IntegerType { IsNullable = isNullable },
            "number" => new NumberType { IsNullable = isNullable },
            "boolean" => new BooleanType { IsNullable = isNullable },
            _ => null
        };
    }
}

using Dara.Api.Authorization;
using Dara.Api.Modules.Plugins.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationSettings;
using Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationTarget;
using Dara.Modules.Plugins.Application.Installations.Commands.ConfirmInstallation;
using Dara.Modules.Plugins.Application.Installations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.Installations.Commands.ReportInstallationFailure;
using Dara.Modules.Plugins.Application.Installations.Commands.UninstallPlugin;
using Dara.Modules.Plugins.Application.Installations.Queries.Dtos;
using Dara.Modules.Plugins.Application.Installations.Queries.GetClientInstallations;
using Dara.Modules.Plugins.Application.Installations.Queries.GetClientManifest;
using Dara.Modules.Plugins.Application.Installations.Queries.GetInstallation;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Plugins.Endpoints;

// the plugin installations of the acting client: the panel manages them (with X-Act-As for a controlled client), the
// device reads its manifest and reports back. Every command takes the acting client, so the module itself keeps an
// installation to its client; confirm and failure have no filter for that reason
public static class InstallationEndpoints
{
    // the exact texts of the contract
    private static readonly HashSet<string> SettingKinds =
    [
        InstallationSettingKinds.DisableMethod,
        InstallationSettingKinds.DefaultParameterValue,
        InstallationSettingKinds.FixedParameterValue
    ];

    public static IEndpointRouteBuilder MapInstallationEndpoints(this IEndpointRouteBuilder app)
    {
        var installations = app.MapGroup(InstallationRoutes.Prefix);

        installations.MapGet("", GetClientInstallationsAsync);
        installations.MapGet(InstallationRoutes.ManifestTemplate, GetClientManifestAsync);
        installations.MapGet(InstallationRoutes.InstallationTemplate, GetInstallationAsync)
            .RequirePermission(PluginsAuth.PluginInstallation, PluginsAuth.Permissions.GetPluginInstallation, "installationId");
        installations.MapPost("", InstallPluginAsync);
        installations.MapPatch(InstallationRoutes.InstallationTemplate, ChangeInstallationTargetAsync)
            .RequirePermission(PluginsAuth.PluginInstallation, PluginsAuth.Permissions.ChangePluginInstallation, "installationId");
        installations.MapPut(InstallationRoutes.SettingsTemplate, ChangeInstallationSettingsAsync)
            .RequirePermission(PluginsAuth.PluginInstallation, PluginsAuth.Permissions.ChangePluginInstallation, "installationId");
        installations.MapDelete(InstallationRoutes.InstallationTemplate, UninstallPluginAsync)
            .RequirePermission(PluginsAuth.PluginInstallation, PluginsAuth.Permissions.RemovePluginInstallation, "installationId");
        installations.MapPost(InstallationRoutes.ConfirmTemplate, ConfirmInstallationAsync);
        installations.MapPost(InstallationRoutes.FailureTemplate, ReportInstallationFailureAsync);

        return app;
    }

    // the view of the panel: every installation of the acting client with its settings
    private static async Task<Ok<ListResponse<InstallationResponse>>> GetClientInstallationsAsync(ActingClient acting, IPluginsModule plugins)
    {
        var installations = await plugins.ExecuteQueryAsync<GetClientInstallationsQuery, List<InstallationDto>>(
            new GetClientInstallationsQuery(acting.ClientId));

        return TypedResults.Ok(new ListResponse<InstallationResponse>(installations.Select(i => i.ToResponse()).ToList()));
    }

    // the view of the device: target and installed release with their hashes and the methods with the merged values
    private static async Task<Ok<ListResponse<ManifestEntryResponse>>> GetClientManifestAsync(ActingClient acting, IPluginsModule plugins)
    {
        var manifest = await plugins.ExecuteQueryAsync<GetClientManifestQuery, List<ManifestEntryDto>>(new GetClientManifestQuery(acting.ClientId));
        return TypedResults.Ok(new ListResponse<ManifestEntryResponse>(manifest.Select(e => e.ToResponse()).ToList()));
    }

    // the settings with the outdated ones marked and whether an update waits for a consent
    private static async Task<Results<Ok<InstallationResponse>, ProblemHttpResult>> GetInstallationAsync(Guid installationId,
        IPluginsModule plugins)
    {
        var installation = await plugins.ExecuteQueryAsync<GetInstallationQuery, InstallationDto?>(new GetInstallationQuery(installationId));
        if (installation is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(installation.ToResponse());
    }

    // a client that is not a plugin host 409 client_cannot_host_plugins, one that plugins do not know yet 409
    // client_not_ready, the same plugin again 409 plugin_already_installed
    private static async Task<Results<Created<CreatedResponse>, ProblemHttpResult>> InstallPluginAsync(InstallPluginRequest request,
        ActingClient acting, PermissionChecker checker, IPluginsModule plugins, CancellationToken cancellationToken)
    {
        if (await checker.CheckAsync(acting, PluginsAuth.Plugin, PluginsAuth.Permissions.InstallPlugin, request.PluginId, cancellationToken) is { } problem)
            return problem;

        var installationId = await plugins.ExecuteCommandAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(acting.ClientId, request.PluginId));
        return TypedResults.Created(InstallationRoutes.Installation(installationId), new CreatedResponse(installationId));
    }

    // the consent to an update: a release of the same plugin. Another release is new code for the device, so it needs the
    // same permission on the plugin as an install; another documentation of the release it already has does not
    private static async Task<Results<NoContent, ProblemHttpResult>> ChangeInstallationTargetAsync(Guid installationId,
        ChangeInstallationTargetRequest request, ActingClient acting, PermissionChecker checker, IPluginsModule plugins, CancellationToken cancellationToken)
    {
        var installation = await plugins.ExecuteQueryAsync<GetInstallationQuery, InstallationDto?>(new GetInstallationQuery(installationId));
        if (installation is null)
            return ApiProblems.NotFound();

        if (request.TargetReleaseId != installation.TargetReleaseId
            && await checker.CheckAsync(acting, PluginsAuth.Plugin, PluginsAuth.Permissions.InstallPlugin, installation.PluginId, cancellationToken) is { } problem)
            return problem;

        await plugins.ExecuteCommandAsync(new ChangeInstallationTargetCommand(installationId, acting.ClientId, request.TargetReleaseId,
            request.TargetDocumentationId));
        return TypedResults.NoContent();
    }

    // the whole list; a value of the wrong type, a parameter that is not configurable or a hidden one with a default 400
    private static async Task<Results<NoContent, ProblemHttpResult>> ChangeInstallationSettingsAsync(Guid installationId,
        ChangeInstallationSettingsRequest request, ActingClient acting, IPluginsModule plugins)
    {
        var settings = new List<InstallationSetting>();
        foreach (var setting in request.Settings)
        {
            if (!SettingKinds.Contains(setting.Kind))
                return ApiProblems.BadRequest(PluginsErrorCodes.InvalidSettingKind, $"'{setting.Kind}' is not a kind of an installation setting");

            if (ToSetting(setting) is not { } mapped)
                return ApiProblems.BadRequest(CommonErrorCodes.RuleBroken,
                    $"the setting '{setting.Kind}' of the method '{setting.MethodKey}' needs the method, and a value setting its parameter and value");

            settings.Add(mapped);
        }

        await plugins.ExecuteCommandAsync(new ChangeInstallationSettingsCommand(installationId, acting.ClientId, settings));
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> UninstallPluginAsync(Guid installationId, ActingClient acting, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new UninstallPluginCommand(installationId, acting.ClientId));
        return TypedResults.NoContent();
    }

    // the device downloaded the release and checked its sha-256; a repeat changes nothing
    private static async Task<NoContent> ConfirmInstallationAsync(Guid installationId, ConfirmInstallationRequest request, ActingClient acting,
        IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new ConfirmInstallationCommand(acting.ClientId, installationId, request.ReleaseId, request.Hash));
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ReportInstallationFailureAsync(Guid installationId, ReportInstallationFailureRequest request,
        ActingClient acting, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new ReportInstallationFailureCommand(acting.ClientId, installationId, request.ReleaseId, request.Reason));
        return TypedResults.NoContent();
    }

    // the texts of InstallationSettingKinds; null for a missing method, or a value setting without its parameter or value
    private static InstallationSetting? ToSetting(InstallationSettingRequest setting)
    {
        if (string.IsNullOrWhiteSpace(setting.MethodKey))
            return null;

        var hasValue = !string.IsNullOrWhiteSpace(setting.ParameterName) && setting.ValueJson is not null;
        return setting.Kind switch
        {
            InstallationSettingKinds.DisableMethod => new DisableMethod(setting.MethodKey),
            InstallationSettingKinds.DefaultParameterValue when hasValue =>
                new DefaultParameterValue(setting.MethodKey, setting.ParameterName!, setting.ValueJson!),
            InstallationSettingKinds.FixedParameterValue when hasValue =>
                new FixedParameterValue(setting.MethodKey, setting.ParameterName!, setting.ValueJson!),
            _ => null
        };
    }
}

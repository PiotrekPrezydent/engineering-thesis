using Dara.Api.Modules.Contracts;
using Dara.Modules.Plugins.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Plugins;

// the installations of plugins the caller sees; the client of an installation is the client that sends the request,
// confirm and failure are what the client reports after it installed the plugin
public static class PluginInstallationsEndpoints
{
    public static IEndpointRouteBuilder MapPluginInstallationsEndpoints(this IEndpointRouteBuilder app)
    {
        var installations = app.MapGroup("/plugin-installations").RequireAuthorization();

        installations.MapGet("", ListInstallationsAsync);
        installations.MapPost("", InstallAsync);
        installations.MapGet("/{installationId:guid}", GetInstallationAsync);
        installations.MapDelete("/{installationId:guid}", UninstallAsync);
        installations.MapPatch("/{installationId:guid}", UpdateInstallationAsync);
        installations.MapPatch("/{installationId:guid}/functions/{functionName}", UpdateFunctionAsync);
        installations.MapPut("/{installationId:guid}/variables/{variableId:guid}", SetVariableAsync);
        installations.MapDelete("/{installationId:guid}/variables/{variableId:guid}", ResetVariableAsync);
        installations.MapPost("/{installationId:guid}/confirm", ConfirmAsync);
        installations.MapPost("/{installationId:guid}/failure", ReportFailureAsync);

        return app;
    }

    private static async Task<IResult> ListInstallationsAsync(IPluginsModule module, Guid clientId, [AsParameters] ListPluginInstallationsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> InstallAsync(IPluginsModule module, Guid clientId, InstallPluginRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetInstallationAsync(IPluginsModule module, Guid clientId, [AsParameters] GetPluginInstallationRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> UninstallAsync(IPluginsModule module, Guid clientId, [AsParameters] UninstallPluginRequest request)
    {
        return TypedResults.Ok();
    }

    // on or off, auto-update, an update to a release
    private static async Task<IResult> UpdateInstallationAsync(IPluginsModule module, Guid clientId, Guid installationId, UpdatePluginInstallationRequest request)
    {
        return TypedResults.Ok();
    }

    // a function on or off
    private static async Task<IResult> UpdateFunctionAsync(IPluginsModule module, Guid clientId, Guid installationId, string functionName,
        UpdateInstalledFunctionRequest request)
    {
        return TypedResults.Ok();
    }

    // overrides a variable of the plugin for this installation
    private static async Task<IResult> SetVariableAsync(IPluginsModule module, Guid clientId, Guid installationId, Guid variableId,
        SetInstallationVariableRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ResetVariableAsync(IPluginsModule module, Guid clientId, [AsParameters] ResetInstallationVariableRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ConfirmAsync(IPluginsModule module, Guid clientId, Guid installationId, ConfirmInstallationRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ReportFailureAsync(IPluginsModule module, Guid clientId, Guid installationId, ReportInstallationFailureRequest request)
    {
        return TypedResults.Ok();
    }
}

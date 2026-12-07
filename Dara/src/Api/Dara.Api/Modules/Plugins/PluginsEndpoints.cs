using Dara.Api.Modules.Contracts;
using Dara.Modules.Plugins.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Plugins;

// the plugins the caller has access to, the descriptions and bindings of their functions and their variables
public static class PluginsEndpoints
{
    public static IEndpointRouteBuilder MapPluginsEndpoints(this IEndpointRouteBuilder app)
    {
        var plugins = app.MapGroup("/plugins").RequireAuthorization();

        plugins.MapGet("", ListPluginsAsync);
        plugins.MapGet("/{pluginId:guid}", GetPluginAsync);
        plugins.MapPatch("/{pluginId:guid}", UpdatePluginAsync);
        plugins.MapDelete("/{pluginId:guid}", DeletePluginAsync);

        plugins.MapPut("/{pluginId:guid}/functions/{functionName}/description", DescribeFunctionAsync);
        plugins.MapPut("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/description", DescribeParameterAsync);
        plugins.MapPut("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/binding", BindParameterAsync);
        plugins.MapDelete("/{pluginId:guid}/functions/{functionName}/parameters/{parameterName}/binding", UnbindParameterAsync);

        plugins.MapPost("/{pluginId:guid}/variables", AddVariableAsync);
        plugins.MapDelete("/{pluginId:guid}/variables/{variableId:guid}", DeleteVariableAsync);

        return app;
    }

    private static async Task<IResult> ListPluginsAsync(IPluginsModule module, Guid clientId, [AsParameters] ListPluginsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetPluginAsync(IPluginsModule module, Guid clientId, [AsParameters] GetPluginRequest request)
    {
        return TypedResults.Ok();
    }

    // metadata and auto-update
    private static async Task<IResult> UpdatePluginAsync(IPluginsModule module, Guid clientId, Guid pluginId, UpdatePluginRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DeletePluginAsync(IPluginsModule module, Guid clientId, [AsParameters] DeletePluginRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DescribeFunctionAsync(IPluginsModule module, Guid clientId, Guid pluginId, string functionName, DescribeFunctionRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DescribeParameterAsync(IPluginsModule module, Guid clientId, Guid pluginId, string functionName, string parameterName,
        DescribeParameterRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> BindParameterAsync(IPluginsModule module, Guid clientId, Guid pluginId, string functionName, string parameterName,
        BindParameterRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> UnbindParameterAsync(IPluginsModule module, Guid clientId, [AsParameters] UnbindParameterRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> AddVariableAsync(IPluginsModule module, Guid clientId, Guid pluginId, AddPluginVariableRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DeleteVariableAsync(IPluginsModule module, Guid clientId, [AsParameters] DeletePluginVariableRequest request)
    {
        return TypedResults.Ok();
    }
}

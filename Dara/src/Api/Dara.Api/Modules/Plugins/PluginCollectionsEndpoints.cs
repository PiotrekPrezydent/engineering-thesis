using Dara.Api.Modules.Contracts;
using Dara.Modules.Plugins.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Plugins;

// the plugin collections the caller has access to and their subscriptions (a delete instead of an unsubscribe post)
public static class PluginCollectionsEndpoints
{
    public static IEndpointRouteBuilder MapPluginCollectionsEndpoints(this IEndpointRouteBuilder app)
    {
        var collections = app.MapGroup("/plugin-collections").RequireAuthorization();

        collections.MapGet("", ListCollectionsAsync);
        collections.MapPost("", CreateCollectionAsync);
        collections.MapGet("/{collectionId:guid}", GetCollectionAsync);
        collections.MapDelete("/{collectionId:guid}", DeleteCollectionAsync);
        collections.MapPost("/{collectionId:guid}/subscribe", SubscribeAsync);
        collections.MapDelete("/{collectionId:guid}/subscribe", UnsubscribeAsync);

        return app;
    }

    private static async Task<IResult> ListCollectionsAsync(IPluginsModule module, Guid clientId, [AsParameters] ListPluginCollectionsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> CreateCollectionAsync(IPluginsModule module, Guid clientId, CreatePluginCollectionRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetCollectionAsync(IPluginsModule module, Guid clientId, [AsParameters] GetPluginCollectionRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DeleteCollectionAsync(IPluginsModule module, Guid clientId, [AsParameters] DeletePluginCollectionRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> SubscribeAsync(IPluginsModule module, Guid clientId, [AsParameters] SubscribePluginCollectionRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> UnsubscribeAsync(IPluginsModule module, Guid clientId, [AsParameters] UnsubscribePluginCollectionRequest request)
    {
        return TypedResults.Ok();
    }
}

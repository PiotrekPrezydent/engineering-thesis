using Dara.Api.Modules.Contracts;
using Dara.Modules.Plugins.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Plugins;

// the file storage servers the caller sees; the body of a new server has everything the server needs
public static class StorageServerEndpoints
{
    public static IEndpointRouteBuilder MapStorageServerEndpoints(this IEndpointRouteBuilder app)
    {
        var servers = app.MapGroup("/storage-servers").RequireAuthorization();

        servers.MapGet("", ListStorageServersAsync);
        servers.MapPost("", AddStorageServerAsync);
        servers.MapGet("/{storageServerId:guid}", GetStorageServerAsync);
        servers.MapDelete("/{storageServerId:guid}", DeleteStorageServerAsync);

        return app;
    }

    private static async Task<IResult> ListStorageServersAsync(IPluginsModule module, Guid clientId, [AsParameters] ListStorageServersRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> AddStorageServerAsync(IPluginsModule module, Guid clientId, AddStorageServerRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetStorageServerAsync(IPluginsModule module, Guid clientId, [AsParameters] GetStorageServerRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DeleteStorageServerAsync(IPluginsModule module, Guid clientId, [AsParameters] DeleteStorageServerRequest request)
    {
        return TypedResults.Ok();
    }
}

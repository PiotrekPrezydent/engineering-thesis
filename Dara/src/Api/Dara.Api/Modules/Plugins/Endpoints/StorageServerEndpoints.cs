using Dara.Api.Authorization;
using Dara.Api.Modules.Plugins.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.ChangeStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RegisterStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RemoveStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Commands.RequestStorageServerScan;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.Dtos;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServer;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServers;
using Dara.Modules.Plugins.Application.FileStorageServers.Queries.GetStorageServerScan;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Plugins.Endpoints;

// the file storage servers the caller sees: the default one and those its account owns or reads; the owner is the
// account. Who else may use a server, the owner says with the relation reader (POST /authorization/relations)
public static class StorageServerEndpoints
{
    public static IEndpointRouteBuilder MapStorageServerEndpoints(this IEndpointRouteBuilder app)
    {
        var servers = app.MapGroup(StorageServerRoutes.Prefix);

        servers.MapGet("", GetStorageServersAsync);
        // every client of an account may register one (the console has a command for it), the server belongs to the account
        servers.MapPost("", RegisterStorageServerAsync);
        servers.MapGet(StorageServerRoutes.StorageServerTemplate, GetStorageServerAsync)
            .RequirePermission(PluginsAuth.StorageServer, PluginsAuth.Permissions.GetStorageServer, "serverId");
        servers.MapPatch(StorageServerRoutes.StorageServerTemplate, ChangeStorageServerAsync)
            .RequirePermission(PluginsAuth.StorageServer, PluginsAuth.Permissions.ChangeStorageServer, "serverId");
        servers.MapDelete(StorageServerRoutes.StorageServerTemplate, RemoveStorageServerAsync)
            .RequirePermission(PluginsAuth.StorageServer, PluginsAuth.Permissions.RemoveStorageServer, "serverId");
        servers.MapGet(StorageServerRoutes.ScanTemplate, GetStorageServerScanAsync)
            .RequirePermission(PluginsAuth.StorageServer, PluginsAuth.Permissions.ChangeStorageServer, "serverId");
        servers.MapPost(StorageServerRoutes.ScanTemplate, ScanStorageServerAsync)
            .RequirePermission(PluginsAuth.StorageServer, PluginsAuth.Permissions.ChangeStorageServer, "serverId");

        return app;
    }

    // a new server shows up here a moment after its relations are written: a list is asked once, without the second check
    private static async Task<Ok<ListResponse<StorageServerResponse>>> GetStorageServersAsync(ActingClient acting,
        IAuthorizationModule authorization, IPluginsModule plugins)
    {
        var ids = await authorization.ExecuteQueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(
            new LookupResourcesQuery(acting.ClientId, PluginsAuth.StorageServer, PluginsAuth.Permissions.GetStorageServer));
        var servers = await plugins.ExecuteQueryAsync<GetStorageServersQuery, List<StorageServerDto>>(new GetStorageServersQuery(ids.ToList()));

        return TypedResults.Ok(new ListResponse<StorageServerResponse>(servers.Select(s => s.ToResponse()).ToList()));
    }

    // a type no handler of the host knows 400 unknown_storage_type
    private static async Task<Created<CreatedResponse>> RegisterStorageServerAsync(RegisterStorageServerRequest request, ActingClient acting,
        IPluginsModule plugins)
    {
        var serverId = await plugins.ExecuteCommandAsync<RegisterStorageServerCommand, Guid>(
            new RegisterStorageServerCommand(acting.UserId, request.Name, request.ServerTypeName, request.Url, request.AuthConfig));

        return TypedResults.Created(StorageServerRoutes.StorageServer(serverId), new CreatedResponse(serverId));
    }

    // without the credentials
    private static async Task<Results<Ok<StorageServerResponse>, ProblemHttpResult>> GetStorageServerAsync(Guid serverId, IPluginsModule plugins)
    {
        var server = await plugins.ExecuteQueryAsync<GetStorageServerQuery, StorageServerDto?>(new GetStorageServerQuery(serverId));
        return server is null ? ApiProblems.NotFound() : TypedResults.Ok(server.ToResponse());
    }

    // null leaves the field as it is
    private static async Task<NoContent> ChangeStorageServerAsync(Guid serverId, ChangeStorageServerRequest request, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new ChangeStorageServerCommand(serverId, request.Name, request.Url, request.AuthConfig));
        return TypedResults.NoContent();
    }

    // a server with live plugins 409 storage_server_in_use, the default one 409 default_storage_server
    private static async Task<NoContent> RemoveStorageServerAsync(Guid serverId, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new RemoveStorageServerCommand(serverId));
        return TypedResults.NoContent();
    }

    // the names of files on the server are only for the ones who may scan it, not for its readers
    private static async Task<Results<Ok<StorageServerScanResponse>, ProblemHttpResult>> GetStorageServerScanAsync(Guid serverId, IPluginsModule plugins)
    {
        var scan = await plugins.ExecuteQueryAsync<GetStorageServerScanQuery, StorageServerScanDto?>(new GetStorageServerScanQuery(serverId));
        return scan is null ? ApiProblems.NotFound() : TypedResults.Ok(scan.ToResponse());
    }

    // the answer does not wait for the scan, StorageServerScanEnded of the hub tells its end; soon after the last scan
    // 409 storage_server_scanned_recently
    private static async Task<Accepted> ScanStorageServerAsync(Guid serverId, IPluginsModule plugins)
    {
        await plugins.ExecuteCommandAsync(new RequestStorageServerScanCommand(serverId));
        return TypedResults.Accepted((string?)null);
    }
}

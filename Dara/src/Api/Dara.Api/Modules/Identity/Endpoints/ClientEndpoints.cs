using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Api.Hubs.Connections;
using Dara.Api.Modules.Identity.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Clients.Commands.IssueClientLoginCode;
using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;
using Dara.Modules.Identity.Application.Clients.Queries.GetClient;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.Users.Commands.CreateClientRegistrationCode;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Identity.Endpoints;

// the clients of the account of the acting client. A revoked client loses its relations, so only the list with
// includeRevoked still shows it
public static class ClientEndpoints
{
    public static IEndpointRouteBuilder MapClientEndpoints(this IEndpointRouteBuilder app)
    {
        var clients = app.MapGroup(ClientRoutes.Prefix);

        clients.MapGet("", GetAccountClientsAsync);
        clients.MapGet(ClientRoutes.MeTemplate, GetCurrentClientAsync);
        clients.MapGet(ClientRoutes.ClientTemplate, GetClientAsync)
            .RequirePermission(IdentityAuth.Client, IdentityAuth.Permissions.GetClient, "clientId");
        clients.MapPatch(ClientRoutes.ClientTemplate, RenameClientAsync)
            .RequirePermission(IdentityAuth.Client, IdentityAuth.Permissions.RenameClient, "clientId");
        clients.MapPost(ClientRoutes.RevokeTemplate, RevokeClientAsync)
            .RequirePermission(IdentityAuth.Client, IdentityAuth.Permissions.RevokeClient, "clientId");
        clients.MapPost(ClientRoutes.RegistrationCodesTemplate, CreateRegistrationCodeAsync)
            .RequireAccountPermission(IdentityAuth.Permissions.CreateClientRegistrationCode);
        clients.MapPost(ClientRoutes.LoginCodesTemplate, IssueLoginCodeAsync)
            .RequirePermission(IdentityAuth.Client, IdentityAuth.Permissions.CreateClientLoginCode, "clientId");

        return app;
    }

    // oldest first, without a cursor
    private static async Task<Ok<ListResponse<ClientResponse>>> GetAccountClientsAsync(bool? includeRevoked, ActingClient acting,
        IIdentityModule identity, ClientConnections connections)
    {
        var clients = await identity.ExecuteQueryAsync<GetAccountClientsQuery, List<ClientDto>>(
            new GetAccountClientsQuery(acting.UserId, includeRevoked ?? false));

        return TypedResults.Ok(new ListResponse<ClientResponse>(clients.Select(c => c.ToResponse(connections)).ToList()));
    }

    // the acting client reads itself: its kind, name and whether it is the main one
    private static Task<Results<Ok<ClientResponse>, ProblemHttpResult>> GetCurrentClientAsync(ActingClient acting,
        IIdentityModule identity, ClientConnections connections)
    {
        return GetClientAsync(acting.ClientId, identity, connections);
    }

    private static async Task<Results<Ok<ClientResponse>, ProblemHttpResult>> GetClientAsync(Guid clientId,
        IIdentityModule identity, ClientConnections connections)
    {
        var client = await identity.ExecuteQueryAsync<GetClientQuery, ClientDto?>(new GetClientQuery(clientId));
        // the relations of a revoked client go a moment after the revoke
        if (client is null || client.IsRevoked)
            return ApiProblems.NotFound();

        return TypedResults.Ok(client.ToResponse(connections));
    }

    // the main client keeps its name (409 main_client); the members of the groups get the new name from the event
    private static async Task<NoContent> RenameClientAsync(Guid clientId, RenameClientRequest request, ActingClient acting, IIdentityModule identity)
    {
        await identity.ExecuteCommandAsync(new RenameClientCommand(acting.UserId, clientId, request.Name));
        return TypedResults.NoContent();
    }

    // final; the main client cannot be revoked (409 main_client). Its token is refused and its hub connections are closed
    // before the answer; ClientRevokedHubHandler repeats both after the event and tells the other clients
    private static async Task<NoContent> RevokeClientAsync(Guid clientId, ActingClient acting, IIdentityModule identity,
        RevokedClientsRegistry revokedClients, ClientConnections connections)
    {
        await identity.ExecuteCommandAsync(new RevokeClientCommand(acting.UserId, clientId));
        revokedClients.Add(clientId);
        connections.Abort(clientId);
        return TypedResults.NoContent();
    }

    // a code for one new client of the account, shown once
    private static async Task<Results<Ok<ClientCodeResponse>, ProblemHttpResult>> CreateRegistrationCodeAsync(ActingClient acting,
        IIdentityModule identity)
    {
        var result = await identity.ExecuteCommandAsync<CreateClientRegistrationCodeCommand, ClientCodeResult>(
            new CreateClientRegistrationCodeCommand(acting.UserId));

        return Code(result);
    }

    // a code for a new copy of the app of an existing client, shown once; the main client gets none (409 main_client)
    private static async Task<Results<Ok<ClientCodeResponse>, ProblemHttpResult>> IssueLoginCodeAsync(Guid clientId, ActingClient acting,
        IIdentityModule identity)
    {
        var result = await identity.ExecuteCommandAsync<IssueClientLoginCodeCommand, ClientCodeResult>(
            new IssueClientLoginCodeCommand(acting.UserId, clientId));

        return Code(result);
    }

    private static Results<Ok<ClientCodeResponse>, ProblemHttpResult> Code(ClientCodeResult result)
    {
        if (!result.Succeeded)
            return result.Error!.Value.ToProblem();

        return TypedResults.Ok(result.ToResponse());
    }
}

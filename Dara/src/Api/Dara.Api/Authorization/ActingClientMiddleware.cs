using Dara.Api.Authentication;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Hub;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetClient;

namespace Dara.Api.Authorization;

// after UseAuthorization: the client of the claim client and its account of the claim sub (the panel cookie and the
// jwt give the same) become the ActingClient of the request, or another client of the account named in X-Act-As (for
// the hub also in the query actAs) when the own client has act_as_client on it. From then on the request has the
// rights of that client only. A request without a session passes unchanged
public sealed class ActingClientMiddleware
{
    private readonly RequestDelegate _next;

    public ActingClientMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IIdentityModule identity, PermissionChecker permissions)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true || !user.HasClaim(c => c.Type == AuthClaims.Client))
        {
            await _next(context);
            return;
        }

        var own = new ActingClient(user.ClientId(), user.UserId());

        var actAs = ReadActAs(context.Request);
        var acting = actAs.Length == 0 ? own : await FindAsync(actAs, own, identity, permissions, context.RequestAborted);
        if (acting is null)
        {
            // one answer for every reason, so it does not tell whether the client exists
            await ApiProblems.BadRequest(CommonErrorCodes.InvalidActAs, "this session cannot act for that client").ExecuteAsync(context);
            return;
        }

        acting.SetOn(context);
        await _next(context);
    }

    // null when the session may not act for it. The module says first whether the client lives in this account: the
    // relations change a moment after a revoke, and a client of another account is refused as fast as an unknown one
    private static async Task<ActingClient?> FindAsync(string actAs, ActingClient own, IIdentityModule identity, PermissionChecker permissions,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(actAs, out var clientId))
            return null;

        if (clientId == own.ClientId)
            return own;

        var client = await identity.ExecuteQueryAsync<GetClientQuery, ClientDto?>(new GetClientQuery(clientId));
        if (client is null || client.IsRevoked || client.UserId != own.UserId)
            return null;

        var refusal = await permissions.CheckAsync(own, IdentityAuth.Client, IdentityAuth.Permissions.ActAsClient, clientId, cancellationToken);
        return refusal is null ? new ActingClient(clientId, own.UserId) : null;
    }

    // a browser cannot set headers on a websocket, so the hub also takes the query
    private static string ReadActAs(HttpRequest request)
    {
        var header = request.Headers[ApiHeaders.ActAs].ToString().Trim();
        if (header.Length > 0 || !request.Path.StartsWithSegments("/" + HubSettings.Name))
            return header;

        return request.Query[HubSettings.ActAsQuery].ToString().Trim();
    }
}

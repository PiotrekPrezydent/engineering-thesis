using Dara.Api.Authentication;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Hub;

namespace Dara.Api.Authorization;

// after UseAuthorization: the client of the claim client and its account of the claim sub (the panel cookie and the
// jwt give the same) become the ActingClient of the request. Acting for another client (X-Act-As, for the hub also
// the query actAs) waits for the expression Self and the permission act_as_client: until then an empty header or the
// own client changes nothing and any other value is 400 invalid_act_as. A request without a session passes unchanged
public sealed class ActingClientMiddleware
{
    private readonly RequestDelegate _next;

    public ActingClientMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true || !user.HasClaim(c => c.Type == AuthClaims.Client))
        {
            await _next(context);
            return;
        }

        var acting = new ActingClient(user.ClientId(), user.UserId());

        var actAs = ReadActAs(context.Request);
        if (actAs.Length > 0 && (!Guid.TryParse(actAs, out var target) || target != acting.ClientId))
        {
            await ApiProblems.BadRequest(CommonErrorCodes.InvalidActAs, "acting for another client is not supported yet").ExecuteAsync(context);
            return;
        }

        context.Features.Set(acting);
        await _next(context);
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

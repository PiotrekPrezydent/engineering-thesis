namespace Dara.Api.Authorization;

// the client a request acts for and its account; ActingClientMiddleware sets it from the claims, an endpoint takes it
// as a parameter. Modules get only ClientId (and UserId where a command is about the account) and never learn which
// way the request came
public sealed record ActingClient(Guid ClientId, Guid UserId)
{
    // a route with a session always has it, so a missing one is a bug of the host (500), not a refused request
    public static ValueTask<ActingClient?> BindAsync(HttpContext context)
    {
        var acting = context.Features.Get<ActingClient>()
            ?? throw new InvalidOperationException("the request has no acting client: the route needs a session and ActingClientMiddleware");

        return ValueTask.FromResult<ActingClient?>(acting);
    }
}

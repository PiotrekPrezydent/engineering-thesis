namespace Dara.Api.Authorization;

// the client a request acts for and its account; ActingClientMiddleware sets it, an endpoint takes it as a parameter.
// Modules get only ClientId (and UserId where a command is about the account) and never learn which way the request
// came
public sealed record ActingClient(Guid ClientId, Guid UserId)
{
    // a route with a session always has it, so a missing one is a bug of the host (500), not a refused request
    public static ActingClient Of(HttpContext context)
    {
        return context.Items[typeof(ActingClient)] as ActingClient
            ?? throw new InvalidOperationException("the request has no acting client: the route needs a session and ActingClientMiddleware");
    }

    public static ValueTask<ActingClient?> BindAsync(HttpContext context)
    {
        return ValueTask.FromResult<ActingClient?>(Of(context));
    }

    // in Items, because a hub connection over long polling gets a copy of the request without its features
    public void SetOn(HttpContext context)
    {
        context.Items[typeof(ActingClient)] = this;
    }
}

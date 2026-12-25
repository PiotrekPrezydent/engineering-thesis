using Dara.Api.Authorization;
using Dara.Api.Extensions;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Values;

namespace Dara.Api.Modules.Groups;

// a filter instead of a policy of the route: only a prompt costs a call of the model, and the channel is in the body; put after
// RequirePermission, so a refused caller uses no attempts
public sealed class LimitPromptsEndpointFilter : IEndpointFilter
{
    private readonly PromptLimiter _limiter;

    public LimitPromptsEndpointFilter(PromptLimiter limiter)
    {
        _limiter = limiter;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // a body that did not bind is null here, the endpoint answers 400
        var request = context.Arguments.OfType<SendGroupMessageRequest>().SingleOrDefault();
        if (request?.Channel != MessageChannels.Agent)
            return await next(context);

        using var lease = _limiter.Attempt(ActingClient.Of(context.HttpContext).UserId);
        return lease.IsAcquired ? await next(context) : RateLimitExtensions.Refuse(context.HttpContext, lease);
    }
}

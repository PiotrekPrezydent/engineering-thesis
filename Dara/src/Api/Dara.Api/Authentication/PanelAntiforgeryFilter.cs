using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Microsoft.AspNetCore.Antiforgery;

namespace Dara.Api.Authentication;

// the routes with a file (they have DisableAntiforgery, because minimal api would require a token from every caller
// of a form, also from a client with a jwt): a request with the panel cookie needs a valid token, also when it
// carries a jwt too; a request with a jwt only passes, a browser never adds the Authorization header by itself
public sealed class PanelAntiforgeryFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        if (httpContext.Request.Cookies.ContainsKey(AccountCookie.CookieName))
        {
            var antiforgery = httpContext.RequestServices.GetRequiredService<IAntiforgery>();
            if (!await antiforgery.IsRequestValidAsync(httpContext))
                return ApiProblems.BadRequest(CommonErrorCodes.AntiforgeryInvalid, "the form of the panel has no valid antiforgery token");
        }

        return await next(context);
    }
}

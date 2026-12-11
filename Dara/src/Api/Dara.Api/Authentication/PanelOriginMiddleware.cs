using Dara.Api.Problems;
using Dara.Contracts.Errors;

namespace Dara.Api.Authentication;

// a change sent with the panel cookie (POST, PUT, PATCH, DELETE) must come from the page of the panel:
// Sec-Fetch-Site same-origin, or without that header an Origin equal to this host; otherwise 403 cross_site_request.
// Defence in depth beside SameSite=Strict of the cookie; a request without the cookie (a client with a jwt) passes
public sealed class PanelOriginMiddleware
{
    private const string FetchSiteHeader = "Sec-Fetch-Site";
    private const string SameOrigin = "same-origin";

    private readonly RequestDelegate _next;

    public PanelOriginMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsChange(context.Request.Method)
            && context.Request.Cookies.ContainsKey(AccountCookie.CookieName)
            && !ComesFromPanel(context.Request))
        {
            await ApiProblems.Of(StatusCodes.Status403Forbidden, CommonErrorCodes.CrossSiteRequest,
                "a change with the panel cookie must come from the panel").ExecuteAsync(context);
            return;
        }

        await _next(context);
    }

    private static bool IsChange(string method)
    {
        return HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
    }

    private static bool ComesFromPanel(HttpRequest request)
    {
        var fetchSite = request.Headers[FetchSiteHeader].ToString();
        if (fetchSite.Length > 0)
            return string.Equals(fetchSite, SameOrigin, StringComparison.OrdinalIgnoreCase);

        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0
            && string.Equals(origin, $"{request.Scheme}://{request.Host.Value}", StringComparison.OrdinalIgnoreCase);
    }
}

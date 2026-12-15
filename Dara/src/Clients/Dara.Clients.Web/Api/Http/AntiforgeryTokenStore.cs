using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Http;

// the token for form uploads: fetched once after login, refreshed and retried once after a 400 antiforgery failure
public sealed class AntiforgeryTokenStore(PanelHttp api)
{
    private AntiforgeryTokenResponse? token;

    public void Clear() => token = null;

    // sends a form request with the header of the token; build is called again for the retry
    public async Task<ApiResult<T>> SendFormAsync<T>(Func<HttpRequestMessage> build, CancellationToken cancellation = default)
    {
        var result = await SendOnceAsync<T>(build, cancellation);
        if (result.Status != 400 || result.Problem?.Code is not (null or "antiforgery"))
            return result;

        token = null;
        return await SendOnceAsync<T>(build, cancellation);
    }

    private async Task<ApiResult<T>> SendOnceAsync<T>(Func<HttpRequestMessage> build, CancellationToken cancellation)
    {
        if (token is null)
        {
            var fetched = await api.GetAsync<AntiforgeryTokenResponse>(AccountRoutes.Antiforgery, cancellation);
            if (!fetched.Ok || fetched.Value is null)
                return ApiResult<T>.Fail(fetched.Problem ?? ApiProblem.Local("No antiforgery token."));
            token = fetched.Value;
        }

        var current = token;
        return await api.SendAsync<T>(() =>
        {
            var message = build();
            message.Headers.TryAddWithoutValidation(current.HeaderName ?? "RequestVerificationToken", current.RequestToken);
            return message;
        }, cancellation);
    }
}

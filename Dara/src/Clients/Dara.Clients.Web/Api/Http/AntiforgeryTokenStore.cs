using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Http;

// the token for the routes with a file (POST /plugins and POST /plugins/{id}/releases): fetched once, sent in the header
// the server names; after a 400 antiforgery_invalid fetched again and the request sent once more; forgotten at sign-out
public sealed class AntiforgeryTokenStore(PanelHttp api)
{
    // the header the server reads when its answer names none
    private const string DefaultHeaderName = "RequestVerificationToken";

    private AntiforgeryTokenResponse? token;

    public void Clear() => token = null;

    // sends a form request with the header of the token; build is called again for the retry
    public async Task<ApiResult<T>> SendFormAsync<T>(Func<HttpRequestMessage> build, CancellationToken cancellation = default)
    {
        var result = await SendOnceAsync<T>(build, cancellation);
        if (result.Problem?.Is(CommonErrorCodes.AntiforgeryInvalid) != true)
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
                return ApiResult<T>.Fail(fetched.Problem ?? ApiProblem.Local("The server gave no antiforgery token."));
            token = fetched.Value;
        }

        var current = token;
        return await api.SendAsync<T>(() =>
        {
            var message = build();
            message.Headers.TryAddWithoutValidation(current.HeaderName ?? DefaultHeaderName, current.RequestToken);
            return message;
        }, cancellation);
    }
}

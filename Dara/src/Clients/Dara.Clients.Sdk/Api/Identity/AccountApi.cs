using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Sdk.Api.Identity;

// the account of the caller; only the panel changes it
public sealed class AccountApi
{
    private readonly DaraHttpClient _http;

    internal AccountApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<AccountResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<AccountResponse>(AccountRoutes.Account, cancellationToken);
    }
}

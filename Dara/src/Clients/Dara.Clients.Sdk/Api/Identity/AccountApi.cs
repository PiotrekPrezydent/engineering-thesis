using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Sdk.Api.Identity;

// the account of the caller; the password and the antiforgery token are routes of the panel only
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

    public Task ChangeEmailAsync(string currentPassword, string newEmail, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Put, AccountRoutes.Email, new ChangeAccountEmailRequest(currentPassword, newEmail),
            cancellationToken);
    }
}

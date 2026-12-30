using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Identity;

// the account of the cookie: its data, e-mail and password (both confirmed by the current password, 403 invalid_password)
// and the antiforgery token for the routes with a file
public sealed class AccountApi(PanelHttp http)
{
    public Task<ApiResult<AccountResponse>> GetAsync(CancellationToken cancellation = default)
        => http.GetAsync<AccountResponse>(AccountRoutes.Account, cancellation);

    public Task<ApiResult> ChangeEmailAsync(string currentPassword, string newEmail, CancellationToken cancellation = default)
        => http.PutAsync(AccountRoutes.Email, new ChangeAccountEmailRequest(currentPassword, newEmail), cancellation);

    public Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellation = default)
        => http.PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(currentPassword, newPassword), cancellation);

    public Task<ApiResult<AntiforgeryTokenResponse>> GetAntiforgeryTokenAsync(CancellationToken cancellation = default)
        => http.GetAsync<AntiforgeryTokenResponse>(AccountRoutes.Antiforgery, cancellation);
}

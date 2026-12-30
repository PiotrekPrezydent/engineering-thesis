using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Identity;

// sign-in of the account with the panel cookie and logout; the routes of device clients (codes, tokens) are not here
public sealed class AuthApi(PanelHttp http)
{
    // 204 and the cookie; 401 invalid_credentials
    public Task<ApiResult> SignInAsync(string login, string password, CancellationToken cancellation = default)
        => http.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest(login, password), cancellation);

    public Task<ApiResult> SignOutAsync(CancellationToken cancellation = default)
        => http.PostAsync(AuthRoutes.Logout, null, cancellation);
}

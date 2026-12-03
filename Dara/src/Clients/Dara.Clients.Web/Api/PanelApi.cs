using System.Net.Http.Json;
using Dara.Clients.Web.Auth;
using Dara.Contracts.Account;
using Dara.Contracts.Auth;
using Dara.Contracts.Clients;
using Microsoft.AspNetCore.Components;

namespace Dara.Clients.Web.Api;

// the one door of the panel to the server: same origin, the browser sends the cookie itself;
// a refused request is an ApiResult, a 401 signs the panel out and goes to the login page
public sealed class PanelApi(HttpClient http, NavigationManager navigation, AccountState account)
{
    public Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken cancellation = default)
        => SendAsync<T>(() => new HttpRequestMessage(HttpMethod.Get, url), cancellation);

    public Task<ApiResult<T>> PostAsync<T>(string url, object? body = null, CancellationToken cancellation = default)
        => SendAsync<T>(() => Build(HttpMethod.Post, url, body), cancellation);

    public async Task<ApiResult> PostAsync(string url, object? body = null, CancellationToken cancellation = default)
        => await SendAsync<object>(() => Build(HttpMethod.Post, url, body), cancellation, readBody: false);

    public async Task<ApiResult> PutAsync(string url, object? body = null, CancellationToken cancellation = default)
        => await SendAsync<object>(() => Build(HttpMethod.Put, url, body), cancellation, readBody: false);

    public Task<ApiResult<T>> PutAsync<T>(string url, object? body = null, CancellationToken cancellation = default)
        => SendAsync<T>(() => Build(HttpMethod.Put, url, body), cancellation);

    public async Task<ApiResult> DeleteAsync(string url, CancellationToken cancellation = default)
        => await SendAsync<object>(() => new HttpRequestMessage(HttpMethod.Delete, url), cancellation, readBody: false);

    // sends a request built by the caller (for example a form upload with the antiforgery header)
    public Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> request, CancellationToken cancellation = default)
        => SendAsync<T>(request, cancellation, readBody: true);

    // typed calls of this step
    public Task<ApiResult<AccountResponse>> GetAccountAsync(CancellationToken cancellation = default)
        => GetAsync<AccountResponse>(AccountRoutes.Account, cancellation);

    public Task<ApiResult> ChangeEmailAsync(string currentPassword, string newEmail)
        => PutAsync(AccountRoutes.Email, new ChangeEmailRequest(currentPassword, newEmail));

    public Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword)
        => PutAsync(AccountRoutes.Password, new ChangePasswordRequest(currentPassword, newPassword));

    public Task<ApiResult<List<AccountClientSnapshot>>> GetClientsAsync(CancellationToken cancellation = default)
        => GetAsync<List<AccountClientSnapshot>>(ClientRoutes.AccountClients, cancellation);

    private static HttpRequestMessage Build(HttpMethod method, string url, object? body)
    {
        var message = new HttpRequestMessage(method, url);
        if (body is not null)
            message.Content = JsonContent.Create(body, body.GetType());
        return message;
    }

    private async Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> request, CancellationToken cancellation, bool readBody)
    {
        try
        {
            using var message = request();
            using var response = await http.SendAsync(message, cancellation);
            var status = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                var value = readBody && response.Content.Headers.ContentLength != 0
                    ? await response.Content.ReadFromJsonAsync<T>(cancellation)
                    : default;
                return ApiResult<T>.Success(value, status);
            }

            var body = await response.Content.ReadAsStringAsync(cancellation);
            if (status == 401)
                SignOut();
            return ApiResult<T>.Fail(ApiProblem.From(status, body));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail(ApiProblem.Network("The server cannot be reached."));
        }
        catch (System.Text.Json.JsonException)
        {
            return ApiResult<T>.Fail(ApiProblem.Network("The server answered with an unexpected body."));
        }
    }

    private void SignOut()
    {
        account.SignOutLocal();
        var path = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        if (path.StartsWith("/login", StringComparison.Ordinal))
            return;
        var target = path == "/" ? "login" : $"login?return={Uri.EscapeDataString(path)}";
        navigation.NavigateTo(target);
    }
}

using System.Net.Http.Json;
using Dara.Clients.Web.Session;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Microsoft.AspNetCore.Components;

namespace Dara.Clients.Web.Api.Http;

// the one door of the panel to the server: same origin, the browser sends the cookie itself;
// a refused request is an ApiResult, a 401 signs the panel out and goes to the login page;
// actAs is a client of the account the panel acts for (the X-Act-As header), without it the panel acts for itself
public sealed class PanelHttp(HttpClient http, NavigationManager navigation, AccountSession account)
{
    public Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken cancellation = default, Guid? actAs = null)
        => SendAsync<T>(() => Build(HttpMethod.Get, url, null, actAs), cancellation);

    // reads a list in its envelope and gives back its items (of a paged list only the first page)
    public async Task<ApiResult<List<T>>> GetListAsync<T>(string url, CancellationToken cancellation = default, Guid? actAs = null)
    {
        var result = await GetAsync<ListResponse<T>>(url, cancellation, actAs);
        return result.Ok
            ? ApiResult<List<T>>.Success(result.Value?.Items.ToList() ?? [], result.Status)
            : ApiResult<List<T>>.Fail(result.Problem!);
    }

    public Task<ApiResult<T>> PostAsync<T>(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => SendAsync<T>(() => Build(HttpMethod.Post, url, body, actAs), cancellation);

    public async Task<ApiResult> PostAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendAsync<object>(() => Build(HttpMethod.Post, url, body, actAs), cancellation, readBody: false);

    public async Task<ApiResult> PutAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendAsync<object>(() => Build(HttpMethod.Put, url, body, actAs), cancellation, readBody: false);

    public Task<ApiResult<T>> PutAsync<T>(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => SendAsync<T>(() => Build(HttpMethod.Put, url, body, actAs), cancellation);

    public async Task<ApiResult> PatchAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendAsync<object>(() => Build(HttpMethod.Patch, url, body, actAs), cancellation, readBody: false);

    public async Task<ApiResult> DeleteAsync(string url, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendAsync<object>(() => Build(HttpMethod.Delete, url, null, actAs), cancellation, readBody: false);

    // sends a request built by the caller (for example a form upload with the antiforgery header)
    public Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> request, CancellationToken cancellation = default)
        => SendAsync<T>(request, cancellation, readBody: true);

    // typed calls of the account
    public Task<ApiResult<AccountResponse>> GetAccountAsync(CancellationToken cancellation = default)
        => GetAsync<AccountResponse>(AccountRoutes.Account, cancellation);

    public Task<ApiResult> ChangeEmailAsync(string currentPassword, string newEmail)
        => PutAsync(AccountRoutes.Email, new ChangeAccountEmailRequest(currentPassword, newEmail));

    public Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword)
        => PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(currentPassword, newPassword));

    public Task<ApiResult<List<ClientResponse>>> GetClientsAsync(CancellationToken cancellation = default)
        => GetListAsync<ClientResponse>(ClientRoutes.Clients(includeRevoked: true), cancellation);

    // the api has no read of one client yet, so the panel finds it in the list of the account
    public async Task<ApiResult<ClientResponse>> GetClientAsync(Guid clientId, CancellationToken cancellation = default)
    {
        var result = await GetClientsAsync(cancellation);
        if (!result.Ok)
            return ApiResult<ClientResponse>.Fail(result.Problem!);
        return result.Value?.FirstOrDefault(c => c.ClientId == clientId) is { } client
            ? ApiResult<ClientResponse>.Success(client, result.Status)
            : ApiResult<ClientResponse>.Fail(ApiProblem.Local("This client does not exist."));
    }

    // adds the X-Act-As header, also to a request built by the caller
    public static void ActAs(HttpRequestMessage message, Guid? clientId)
    {
        if (clientId is { } id)
            message.Headers.TryAddWithoutValidation(ApiHeaders.ActAs, id.ToString());
    }

    private static HttpRequestMessage Build(HttpMethod method, string url, object? body, Guid? actAs)
    {
        var message = new HttpRequestMessage(method, url);
        if (body is not null)
            message.Content = JsonContent.Create(body, body.GetType());
        ActAs(message, actAs);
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

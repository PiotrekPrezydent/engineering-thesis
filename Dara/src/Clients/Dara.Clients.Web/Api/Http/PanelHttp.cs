using System.Net.Http.Json;
using Dara.Clients.Web.Session;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Web.Api.Http;

// the one transport of the panel: same origin, the browser sends the cookie itself, json by PanelJson; every call
// carries X-Act-As of ActingClientState (not the sign-in and the antiforgery token), a 409 that clears by itself is sent
// again (TransientConflicts), a refused request is an ApiResult, and a 401 of a signed-in panel opens the login page
public sealed class PanelHttp(HttpClient http, NavigationManager navigation, IServiceProvider services, ILogger<PanelHttp> logger)
{
    // actAs of one call: null takes the client of ActingClientState, MainClient sends no header (the main client of the
    // session), any other id acts for that client in this one call
    public static readonly Guid MainClient = Guid.Empty;

    // the session classes call the server through this transport, so they are taken when needed, not in the constructor
    private ActingClientState Acting => services.GetRequiredService<ActingClientState>();
    private AccountSession Account => services.GetRequiredService<AccountSession>();

    public Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken cancellation = default, Guid? actAs = null)
        => SendCoreAsync<T>(() => Build(HttpMethod.Get, url, null), actAs, readBody: true, cancellation);

    // reads a list in its envelope and gives back its items (of a paged list only the first page)
    public async Task<ApiResult<List<T>>> GetListAsync<T>(string url, CancellationToken cancellation = default, Guid? actAs = null)
    {
        var result = await GetAsync<ListResponse<T>>(url, cancellation, actAs);
        return result.Ok
            ? ApiResult<List<T>>.Success(result.Value?.Items.ToList() ?? [], result.Status)
            : ApiResult<List<T>>.Fail(result.Problem!);
    }

    public Task<ApiResult<T>> PostAsync<T>(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => SendCoreAsync<T>(() => Build(HttpMethod.Post, url, body), actAs, readBody: true, cancellation);

    public async Task<ApiResult> PostAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendCoreAsync<object>(() => Build(HttpMethod.Post, url, body), actAs, readBody: false, cancellation);

    public async Task<ApiResult> PutAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendCoreAsync<object>(() => Build(HttpMethod.Put, url, body), actAs, readBody: false, cancellation);

    public Task<ApiResult<T>> PutAsync<T>(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => SendCoreAsync<T>(() => Build(HttpMethod.Put, url, body), actAs, readBody: true, cancellation);

    public async Task<ApiResult> PatchAsync(string url, object? body = null, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendCoreAsync<object>(() => Build(HttpMethod.Patch, url, body), actAs, readBody: false, cancellation);

    public async Task<ApiResult> DeleteAsync(string url, CancellationToken cancellation = default, Guid? actAs = null)
        => await SendCoreAsync<object>(() => Build(HttpMethod.Delete, url, null), actAs, readBody: false, cancellation);

    // sends a request built by the caller (a form upload with the antiforgery header); request is called again for a retry
    public Task<ApiResult<T>> SendAsync<T>(Func<HttpRequestMessage> request, CancellationToken cancellation = default, Guid? actAs = null)
        => SendCoreAsync<T>(request, actAs, readBody: true, cancellation);

    // typed calls of the account and the clients, until they move to the classes of their areas
    public Task<ApiResult<AccountResponse>> GetAccountAsync(CancellationToken cancellation = default)
        => GetAsync<AccountResponse>(AccountRoutes.Account, cancellation);

    public Task<ApiResult> ChangeEmailAsync(string currentPassword, string newEmail)
        => PutAsync(AccountRoutes.Email, new ChangeAccountEmailRequest(currentPassword, newEmail));

    public Task<ApiResult> ChangePasswordAsync(string currentPassword, string newPassword)
        => PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(currentPassword, newPassword));

    public Task<ApiResult<List<ClientResponse>>> GetClientsAsync(CancellationToken cancellation = default)
        => GetListAsync<ClientResponse>(ClientRoutes.Clients(includeRevoked: true), cancellation);

    // the api has no read of one client, so the panel finds it in the list of the account
    public async Task<ApiResult<ClientResponse>> GetClientAsync(Guid clientId, CancellationToken cancellation = default)
    {
        var result = await GetClientsAsync(cancellation);
        if (!result.Ok)
            return ApiResult<ClientResponse>.Fail(result.Problem!);
        return result.Value?.FirstOrDefault(c => c.ClientId == clientId) is { } client
            ? ApiResult<ClientResponse>.Success(client, result.Status)
            : ApiResult<ClientResponse>.Fail(ApiProblem.Local("This client does not exist."));
    }

    private static HttpRequestMessage Build(HttpMethod method, string url, object? body)
    {
        var message = new HttpRequestMessage(method, url);
        if (body is not null)
            message.Content = JsonContent.Create(body, body.GetType(), options: PanelJson.Options);
        return message;
    }

    private async Task<ApiResult<T>> SendCoreAsync<T>(Func<HttpRequestMessage> request, Guid? actAs, bool readBody, CancellationToken cancellation)
    {
        for (var retries = 0; ; retries++)
        {
            var result = await SendOnceAsync<T>(request, actAs, readBody, cancellation);
            if (result.Problem is not { } problem || TransientConflicts.NextDelay(problem, retries) is not { } delay)
                return result;

            await Task.Delay(delay, cancellation);
        }
    }

    private async Task<ApiResult<T>> SendOnceAsync<T>(Func<HttpRequestMessage> request, Guid? actAs, bool readBody, CancellationToken cancellation)
    {
        try
        {
            using var message = request();
            var path = PathOf(message);
            AddActAs(message, path, actAs);

            using var response = await http.SendAsync(message, cancellation);
            var status = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                var value = readBody && response.Content.Headers.ContentLength != 0
                    ? await response.Content.ReadFromJsonAsync<T>(PanelJson.Options, cancellation)
                    : default;
                return ApiResult<T>.Success(value, status);
            }

            var problem = ApiProblem.From(status, await response.Content.ReadAsStringAsync(cancellation));
            logger.LogInformation("{Method} {Path} refused: {Status} {Type} trace {TraceId}",
                message.Method, path, status, problem.Type ?? problem.Code, problem.TraceId);
            if (status == 401 && !IsSignIn(path))
                SignedOut();
            return ApiResult<T>.Fail(problem);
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

    // the header of the client the call acts for; a header set by the caller stays
    private void AddActAs(HttpRequestMessage message, string path, Guid? actAs)
    {
        if (message.Headers.Contains(ApiHeaders.ActAs) || IsSessionOnly(path))
            return;

        var clientId = actAs ?? Acting.ActingClientId;
        if (clientId is { } id && id != MainClient)
            message.Headers.TryAddWithoutValidation(ApiHeaders.ActAs, id.ToString());
    }

    private static string PathOf(HttpRequestMessage message)
    {
        var uri = message.RequestUri;
        var text = uri is null ? "" : uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
        var query = text.IndexOf('?');
        return query < 0 ? text : text[..query];
    }

    // sign-in and logout answer 401 for a wrong login, which is no lost session
    private static bool IsSignIn(string path) => path.StartsWith(AuthRoutes.Prefix + "/", StringComparison.Ordinal);

    // sign-in and the antiforgery token belong to the cookie session, never to a client the panel acts for
    private static bool IsSessionOnly(string path) => IsSignIn(path) || path == AccountRoutes.Antiforgery;

    // a 401 of a signed-in panel: the session ended on the server, so the panel forgets it and opens the login page;
    // before the first read of the account a 401 only says that nobody is signed in
    private void SignedOut()
    {
        var account = Account;
        if (account.Current is null)
            return;

        account.SignOutLocal();
        var path = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        if (path.StartsWith("/login", StringComparison.Ordinal))
            return;
        var target = path == "/" ? "login" : $"login?return={Uri.EscapeDataString(path)}";
        navigation.NavigateTo(target);
    }
}

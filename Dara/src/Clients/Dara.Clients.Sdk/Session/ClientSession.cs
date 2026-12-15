using System.Net.Http.Json;
using System.Text.Json;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Session;

// the session of the client: a new client registers with a registration code of the account panel, a known one signs in
// with a login code; the refresh token goes to the state store after every sign-in and every refresh, so a restart goes
// on with the session without a new code
public sealed class ClientSession
{
    // a token that expires sooner is refreshed before it is given out
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly IClientStateStore _store;
    private readonly ILogger _logger;
    // one refresh at a time: two refreshes with one token end the session (refresh_reused); the state is saved under it
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Tokens? _tokens;

    public ClientSession(HttpClient http, IClientStateStore store, ILogger<ClientSession> logger)
    {
        _http = http;
        _store = store;
        _logger = logger;
    }

    // a refused refresh ended the session, the reason says why
    public event Action<string>? Ended;

    public bool IsSignedIn => _tokens != null;
    public Guid? UserId => _tokens?.UserId;
    public Guid? ClientId => _tokens?.ClientId;

    // the session of the state store comes back with no access token: the first token asked for refreshes it, so a
    // client that starts while the server is down keeps its session and tries again on the next connect
    public async Task<bool> ResumeAsync(CancellationToken cancellationToken = default)
    {
        var state = await _store.LoadAsync(cancellationToken);
        await _lock.WaitAsync(cancellationToken);
        try
        {
            _tokens = state is null ? null : new Tokens(state.UserId, state.ClientId, null, DateTime.MinValue, state.RefreshToken);
        }
        finally
        {
            _lock.Release();
        }

        return state != null;
    }

    // a registration code makes this device a new client of the account
    public Task<SignInResult> RegisterAsync(string code, string kind, string? deviceType, string? name, CancellationToken cancellationToken = default)
    {
        return SignInAsync(AuthRoutes.ClientRegister, new RegisterClientRequest(code, kind, deviceType, name), cancellationToken);
    }

    // a login code for a client registered before (the same client on another computer or after a sign-out)
    public Task<SignInResult> LoginAsync(string code, CancellationToken cancellationToken = default)
    {
        return SignInAsync(AuthRoutes.ClientLogin, new SignInClientRequest(code), cancellationToken);
    }

    // used by the hub connection on every (re)connect and by every http request; null without a session
    public async Task<string?> GetAccessTokenAsync()
    {
        string? endedReason;
        await _lock.WaitAsync();
        try
        {
            if (_tokens is null)
                return null;

            if (_tokens.AccessToken is null || _tokens.AccessTokenExpiresAt - DateTime.UtcNow < RefreshMargin)
                endedReason = await RefreshCoreAsync();
            else
                return _tokens.AccessToken;
        }
        finally
        {
            _lock.Release();
        }

        // outside the lock: a handler may ask for a token again
        if (endedReason != null)
        {
            Ended?.Invoke(endedReason);
            return null;
        }

        return _tokens?.AccessToken;
    }

    // the server refused a token that is valid here (a revoked client): one refresh, unless another request refreshed in
    // the meantime; null when the refresh was refused and the session is over
    public async Task<string?> ForceRefreshAsync(string rejectedToken, CancellationToken cancellationToken = default)
    {
        string? endedReason;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_tokens is null)
                return null;

            if (_tokens.AccessToken is not null && _tokens.AccessToken != rejectedToken)
                return _tokens.AccessToken;

            endedReason = await RefreshCoreAsync();
        }
        finally
        {
            _lock.Release();
        }

        if (endedReason != null)
        {
            Ended?.Invoke(endedReason);
            return null;
        }

        return _tokens?.AccessToken;
    }

    // the server ends the session; the tokens and the state go even when the server cannot be reached
    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var accessToken = await GetAccessTokenAsync();
            if (accessToken != null)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, AuthRoutes.Logout);
                request.Headers.Authorization = new("Bearer", accessToken);
                using var response = await _http.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Sign-out answered {Status}, the session is dropped here anyway", (int)response.StatusCode);
            }
        }
        catch (HttpRequestException e)
        {
            _logger.LogWarning("The server could not be reached for the sign-out ({Message}), the session is dropped here anyway", e.Message);
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _tokens = null;
            await _store.ClearAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<SignInResult> SignInAsync<TRequest>(string route, TRequest request, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(route, request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return SignInResult.Failure(await DescribeRefusalAsync(response, cancellationToken));

        var tokens = (await response.Content.ReadFromJsonAsync<AuthTokensResponse>(cancellationToken))!;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await KeepAsync(tokens);
        }
        finally
        {
            _lock.Release();
        }

        return SignInResult.Success(tokens.UserId, tokens.ClientId);
    }

    // under the lock; returns the reason when the server refused the refresh and the session is over. A server that
    // cannot be reached or fails (5xx) throws and keeps the session for the next try
    private async Task<string?> RefreshCoreAsync()
    {
        using var response = await _http.PostAsJsonAsync(AuthRoutes.Refresh, new RefreshSessionRequest(_tokens!.RefreshToken));
        if ((int)response.StatusCode >= 500)
            throw new HttpRequestException($"the refresh answered {(int)response.StatusCode}", null, response.StatusCode);

        if (!response.IsSuccessStatusCode)
        {
            // every refusal of a refresh means: sign in again with a new code
            var reason = await DescribeRefusalAsync(response, CancellationToken.None);
            _logger.LogWarning("The session ended: {Reason}", reason);
            _tokens = null;
            await _store.ClearAsync();
            return reason;
        }

        await KeepAsync((await response.Content.ReadFromJsonAsync<AuthTokensResponse>())!);
        return null;
    }

    // a new refresh token is saved at once: the old one is spent on the server
    private async Task KeepAsync(AuthTokensResponse tokens)
    {
        _tokens = new Tokens(tokens.UserId, tokens.ClientId, tokens.AccessToken, tokens.AccessTokenExpiresAt, tokens.RefreshToken);
        try
        {
            await _store.SaveAsync(new ClientState(tokens.UserId, tokens.ClientId, tokens.RefreshToken), CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the session goes on in memory; after a restart the old token is refused and the client needs a new code
            _logger.LogError("The state of the client could not be saved: {Message}", e.Message);
        }
    }

    // the status and the problem details of a refusal ("code", "detail")
    internal static async Task<string> DescribeRefusalAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        string? code = null;
        string? detail = null;
        try
        {
            using var problem = JsonDocument.Parse(body);
            if (problem.RootElement.ValueKind == JsonValueKind.Object)
            {
                if (problem.RootElement.TryGetProperty("code", out var codeElement))
                    code = codeElement.GetString();
                if (problem.RootElement.TryGetProperty("detail", out var detailElement))
                    detail = detailElement.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return $"{(int)response.StatusCode} {code} {detail ?? body}".Replace("  ", " ").Trim();
    }

    private sealed record Tokens(Guid UserId, Guid ClientId, string? AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken);
}

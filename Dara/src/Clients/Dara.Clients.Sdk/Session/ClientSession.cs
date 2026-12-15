using System.Net.Http.Json;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Sdk.Session;

// the session of the client: a new client registers with a registration code of the account panel, a known one signs in
// with a login code; the refresh token goes to the state store after every sign-in and every refresh, so a restart goes
// on with the session without a new code. Only a refusal of the server ends the session, a network error or a failing
// server keeps it for the next try
public sealed class ClientSession
{
    // a token that expires sooner is refreshed before it is given out
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly IClientStateStore _store;
    private readonly ILogger _logger;
    // one refresh at a time, shared by parallel requests: the server rotates the refresh token and a second use of the
    // old one ends the session (refresh_reused); the tokens and the state change only under it
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Tokens? _tokens;

    public ClientSession(HttpClient http, IClientStateStore store, ILogger<ClientSession> logger)
    {
        _http = http;
        _store = store;
        _logger = logger;
    }

    // the server refused a refresh and the session is over: the code of the problem (e.g. refresh_revoked) and the text
    // of the refusal
    public event Action<string?, string>? Ended;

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

    // a registration code makes this device a new client of the account; kind is one of ClientKinds, appType Pc, Phone,
    // Tablet, Watch or Other
    public Task<SignInResult> RegisterAsync(string code, string kind, string? appType, string? name,
        CancellationToken cancellationToken = default)
    {
        return SignInAsync(AuthRoutes.ClientRegister, new RegisterClientRequest(code, kind, appType, name), cancellationToken);
    }

    // a login code for a client registered before (the same client on another computer or after a sign-out)
    public Task<SignInResult> LoginAsync(string code, CancellationToken cancellationToken = default)
    {
        return SignInAsync(AuthRoutes.ClientLogin, new SignInClientRequest(code), cancellationToken);
    }

    // used by the hub connection on every (re)connect and by every http request; null without a session
    public async Task<string?> GetAccessTokenAsync()
    {
        DaraApiException? refusal;
        await _lock.WaitAsync();
        try
        {
            if (_tokens is null)
                return null;

            if (_tokens.AccessToken is not null && _tokens.AccessTokenExpiresAt - DateTime.UtcNow >= RefreshMargin)
                return _tokens.AccessToken;

            refusal = await RefreshCoreAsync();
        }
        finally
        {
            _lock.Release();
        }

        return refusal is null ? _tokens?.AccessToken : End(refusal);
    }

    // the server refused a token that is valid here (a revoked client, the hub after a 401): one refresh, unless another
    // request refreshed in the meantime; null when the refresh was refused and the session is over
    public async Task<string?> ForceRefreshAsync(string rejectedToken, CancellationToken cancellationToken = default)
    {
        DaraApiException? refusal;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_tokens is null)
                return null;

            if (_tokens.AccessToken is not null && _tokens.AccessToken != rejectedToken)
                return _tokens.AccessToken;

            refusal = await RefreshCoreAsync();
        }
        finally
        {
            _lock.Release();
        }

        return refusal is null ? _tokens?.AccessToken : End(refusal);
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
        using var response = await _http.PostAsJsonAsync(route, request, DaraHttpClient.JsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var refusal = await ProblemReader.ReadAsync(response, cancellationToken);
            return SignInResult.Failure(refusal.Code, refusal.Message);
        }

        var tokens = (await response.Content.ReadFromJsonAsync<AuthTokensResponse>(DaraHttpClient.JsonOptions, cancellationToken))!;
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

    // under the lock; returns the refusal when the server refused the refresh and the session is over. A server that
    // cannot be reached or fails (5xx) throws and keeps the session for the next try
    private async Task<DaraApiException?> RefreshCoreAsync()
    {
        using var response = await _http.PostAsJsonAsync(AuthRoutes.Refresh, new RefreshSessionRequest(_tokens!.RefreshToken),
            DaraHttpClient.JsonOptions);
        if ((int)response.StatusCode >= 500)
            throw new HttpRequestException($"the refresh answered {(int)response.StatusCode}", null, response.StatusCode);

        if (!response.IsSuccessStatusCode)
        {
            // every refusal of a refresh means: sign in again with a new code
            var refusal = await ProblemReader.ReadAsync(response, CancellationToken.None);
            _logger.LogWarning("The session ended: {Reason}", refusal.Message);
            _tokens = null;
            await _store.ClearAsync();
            return refusal;
        }

        await KeepAsync((await response.Content.ReadFromJsonAsync<AuthTokensResponse>(DaraHttpClient.JsonOptions))!);
        return null;
    }

    // outside the lock: a handler may ask for a token again
    private string? End(DaraApiException refusal)
    {
        Ended?.Invoke(refusal.Code, refusal.Message);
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

    private sealed record Tokens(Guid UserId, Guid ClientId, string? AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken);
}

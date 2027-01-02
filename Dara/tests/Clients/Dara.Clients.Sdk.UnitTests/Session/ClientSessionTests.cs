using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk.UnitTests.Session;

// the session on a stub of the auth routes: every new refresh token is saved and only goes to the server that gave it, a
// refused refresh ends the session and a server that fails keeps it
public class ClientSessionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly Uri Server = new("http://dara.test");

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ClientId = Guid.NewGuid();

    [Fact]
    public async Task SignInSavesTheRefreshToken()
    {
        var store = new MemoryStateStore();
        var server = new StubServer { [AuthRoutes.ClientLogin] = _ => Tokens("refresh-1") };
        var session = Session(server, store);

        var result = await session.LoginAsync("code", Token);

        Assert.Equal(SignInResult.Success(UserId, ClientId), result);
        Assert.Equal(new ClientState(UserId, ClientId, "refresh-1", Server), store.State);
        Assert.Equal("access-refresh-1", await session.GetAccessTokenAsync(Token));
    }

    [Fact]
    public async Task ResumedSessionRefreshesOnTheFirstTokenAndSavesTheNewRefreshToken()
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1", Server) };
        var server = new StubServer { [AuthRoutes.Refresh] = request => Tokens(request.Contains("refresh-1") ? "refresh-2" : "wrong") };
        var session = Session(server, store);

        Assert.True(await session.ResumeAsync(Token));
        Assert.Equal(ClientId, session.ClientId);

        Assert.Equal("access-refresh-2", await session.GetAccessTokenAsync(Token));
        Assert.Equal("refresh-2", store.State!.RefreshToken);
        // the new access token is valid for an hour, no second refresh
        Assert.Equal("access-refresh-2", await session.GetAccessTokenAsync(Token));
        Assert.Equal(1, server.Calls(AuthRoutes.Refresh));
    }

    [Fact]
    public async Task RefusedRefreshEndsTheSessionAndClearsTheState()
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1") };
        var server = new StubServer
        {
            [AuthRoutes.Refresh] = _ => Problem(HttpStatusCode.Unauthorized, IdentityErrorCodes.RefreshReused, "used twice")
        };
        var session = Session(server, store);
        string? endedCode = null;
        string? ended = null;
        session.Ended += (code, reason) => (endedCode, ended) = (code, reason);
        await session.ResumeAsync(Token);

        Assert.Null(await session.GetAccessTokenAsync(Token));

        Assert.False(session.IsSignedIn);
        Assert.Null(store.State);
        Assert.Equal(IdentityErrorCodes.RefreshReused, endedCode);
        Assert.Contains("used twice", ended);
    }

    // who answers at this address did not get the token from here, and it may keep it
    [Fact]
    public async Task SessionOfAnotherServerIsNotSentToThisOne()
    {
        var state = new ClientState(UserId, ClientId, "refresh-1", new Uri("https://other.test"));
        var store = new MemoryStateStore { State = state };
        var server = new StubServer { [AuthRoutes.Refresh] = _ => Tokens("refresh-2") };
        var session = Session(server, store);

        Assert.False(await session.ResumeAsync(Token));
        Assert.Null(await session.GetAccessTokenAsync(Token));

        Assert.Equal(0, server.Calls(AuthRoutes.Refresh));
        Assert.Equal(state, store.State);
    }

    // the server gives a second use of one refresh token as a theft and ends the session
    [Fact]
    public async Task ParallelRequestsShareOneRefresh()
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1") };
        var server = new StubServer { [AuthRoutes.Refresh] = _ => Tokens("refresh-2") };
        var answer = new TaskCompletionSource();
        server.Wait = answer.Task;
        var session = Session(server, store);
        await session.ResumeAsync(Token);

        var requests = Enumerable.Range(0, 5).Select(_ => session.GetAccessTokenAsync(Token)).ToList();
        answer.SetResult();

        Assert.All(await Task.WhenAll(requests), token => Assert.Equal("access-refresh-2", token));
        Assert.Equal(1, server.Calls(AuthRoutes.Refresh));
    }

    // the server ends the tokens from before when it takes a login code, so a refresh with one of them would end the session
    [Fact]
    public async Task RefreshAskedForDuringASignInGetsTheNewToken()
    {
        var server = new StubServer { [AuthRoutes.ClientLogin] = _ => Tokens("refresh-1") };
        var session = Session(server, new MemoryStateStore());
        await session.LoginAsync("CODE-1", Token);
        var old = (await session.GetAccessTokenAsync(Token))!;
        server[AuthRoutes.ClientLogin] = _ => Tokens("refresh-2");
        server[AuthRoutes.Refresh] = _ => Problem(HttpStatusCode.Unauthorized, "refresh_revoked", "the session was revoked");
        var answer = new TaskCompletionSource();
        server.Wait = answer.Task;

        var signIn = session.LoginAsync("CODE-2", Token);
        var refreshed = session.ForceRefreshAsync(old, Token);
        answer.SetResult();

        Assert.True((await signIn).Succeeded);
        Assert.Equal("access-refresh-2", await refreshed);
        Assert.Equal(0, server.Calls(AuthRoutes.Refresh));
    }

    // a server that fails, and a proxy or another program in its place, whose refusals have no code of dara
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task ServerThatGivesNoAnswerKeepsTheSessionForTheNextTry(HttpStatusCode status)
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1") };
        var server = new StubServer { [AuthRoutes.Refresh] = _ => new HttpResponseMessage(status) };
        var session = Session(server, store);
        await session.ResumeAsync(Token);

        await Assert.ThrowsAsync<HttpRequestException>(() => session.GetAccessTokenAsync(Token));

        Assert.True(session.IsSignedIn);
        Assert.Equal("refresh-1", store.State!.RefreshToken);
    }

    // a login page of a network, and a json of another service
    [Theory]
    [InlineData("<html></html>")]
    [InlineData("{}")]
    public async Task AnswerOfAnotherProgramIsNoSessionAndEndsNone(string body)
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1") };
        var server = new StubServer { [AuthRoutes.ClientLogin] = Other, [AuthRoutes.Refresh] = Other };
        var session = Session(server, store);

        await Assert.ThrowsAsync<HttpRequestException>(() => session.LoginAsync("code", Token));
        Assert.False(session.IsSignedIn);

        await session.ResumeAsync(Token);
        await Assert.ThrowsAsync<HttpRequestException>(() => session.GetAccessTokenAsync(Token));
        Assert.True(session.IsSignedIn);
        Assert.Equal("refresh-1", store.State!.RefreshToken);

        HttpResponseMessage Other(string _) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    }

    // a file of the state that another program holds must not hide the end of the session
    [Fact]
    public async Task RefusedRefreshEndsTheSessionAlsoWhenTheStateStays()
    {
        var store = new MemoryStateStore { State = new ClientState(UserId, ClientId, "refresh-1"), ClearFailure = new IOException("in use") };
        var server = new StubServer
        {
            [AuthRoutes.Refresh] = _ => Problem(HttpStatusCode.Unauthorized, IdentityErrorCodes.RefreshRevoked, "revoked")
        };
        var session = Session(server, store);
        string? endedCode = null;
        session.Ended += (code, _) => endedCode = code;
        await session.ResumeAsync(Token);

        Assert.Null(await session.GetAccessTokenAsync(Token));

        Assert.False(session.IsSignedIn);
        Assert.Equal(IdentityErrorCodes.RefreshRevoked, endedCode);
    }

    [Fact]
    public async Task RefusedSignInSaysWhyAndKeepsNoSession()
    {
        var store = new MemoryStateStore();
        var server = new StubServer
        {
            [AuthRoutes.ClientRegister] = _ => Problem(HttpStatusCode.Unauthorized, IdentityErrorCodes.InvalidRegistrationCode, "expired")
        };
        var session = Session(server, store);

        var result = await session.RegisterAsync("code", ClientKinds.PluginHost, "Pc", null, Token);

        Assert.False(result.Succeeded);
        Assert.Equal(IdentityErrorCodes.InvalidRegistrationCode, result.ErrorCode);
        Assert.Contains("expired", result.Error);
        Assert.False(session.IsSignedIn);
        Assert.Null(store.State);
    }

    [Fact]
    public async Task LogoutClearsTheStateEvenWhenTheServerIsDown()
    {
        var store = new MemoryStateStore();
        var server = new StubServer { [AuthRoutes.ClientLogin] = _ => Tokens("refresh-1") };
        var session = Session(server, store);
        await session.LoginAsync("code", Token);
        server[AuthRoutes.Logout] = _ => throw new HttpRequestException("down");

        await session.LogoutAsync(Token);

        Assert.False(session.IsSignedIn);
        Assert.Null(store.State);
    }

    private static ClientSession Session(StubServer server, IClientStateStore store)
    {
        var http = new HttpClient(server) { BaseAddress = Server };
        return new ClientSession(http, store, NullLogger<ClientSession>.Instance);
    }

    private static HttpResponseMessage Tokens(string refreshToken)
    {
        var tokens = new AuthTokensResponse($"access-{refreshToken}", DateTime.UtcNow.AddHours(1), refreshToken, DateTime.UtcNow.AddDays(30), UserId, ClientId);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(tokens) };
    }

    private static HttpResponseMessage Problem(HttpStatusCode status, string code, string detail)
    {
        return new HttpResponseMessage(status) { Content = JsonContent.Create(new { code, detail }) };
    }

    private sealed class MemoryStateStore : IClientStateStore
    {
        public ClientState? State { get; set; }

        public Exception? ClearFailure { get; init; }

        public Task<ClientState?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(State);

        public Task SaveAsync(ClientState state, CancellationToken cancellationToken = default)
        {
            State = state;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            if (ClearFailure is not null)
                return Task.FromException(ClearFailure);

            State = null;
            return Task.CompletedTask;
        }
    }

    // a route answers with a function of the request body
    private sealed class StubServer : HttpMessageHandler
    {
        private readonly Dictionary<string, Func<string, HttpResponseMessage>> _routes = new();
        private readonly Dictionary<string, int> _calls = new();

        public Func<string, HttpResponseMessage> this[string route]
        {
            set => _routes[route] = value;
        }

        // an answer comes after it
        public Task Wait { get; set; } = Task.CompletedTask;

        public int Calls(string route) => _calls.GetValueOrDefault(route);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var route = request.RequestUri!.AbsolutePath;
            _calls[route] = Calls(route) + 1;
            await Wait;
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return _routes.TryGetValue(route, out var answer) ? answer(body) : new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}

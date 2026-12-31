using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Session;
using Dara.Clients.Sdk.State;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Sdk.UnitTests.Http;

// one request on a server that takes only the newest access token
public sealed class DaraHttpClientTests : IDisposable
{
    private const string Path = "/things";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TemporaryFolder _folder = new();
    private readonly StubServer _server = new();

    [Fact]
    public async Task RefusedAccessTokenIsRefreshedAndTheRequestSentAgain()
    {
        var (client, session) = await SignInAsync();
        _server.ValidToken = "access-2";

        await client.SendAsync(HttpMethod.Post, Path, new { name = "lamp" }, Token);

        Assert.True(session.IsSignedIn);
        Assert.Equal(["access-1", "access-2"], _server.Tokens);
        Assert.All(_server.Bodies, body => Assert.Contains("lamp", body));
    }

    [Fact]
    public async Task RevokedDeviceEndsItsSessionAtItsNextRequest()
    {
        var (client, session) = await SignInAsync();
        _server.ValidToken = null;
        string? ended = null;
        session.Ended += (code, _) => ended = code;

        var refusal = await Assert.ThrowsAsync<DaraApiException>(() => client.SendAsync(HttpMethod.Post, Path, null, Token));

        Assert.Equal(HttpStatusCode.Unauthorized, refusal.StatusCode);
        Assert.Equal(IdentityErrorCodes.RefreshRevoked, ended);
        Assert.False(session.IsSignedIn);
        Assert.Single(_server.Tokens);
    }

    [Fact]
    public async Task RefusalForNowIsSentAgainAndAnyOtherGoesToTheCaller()
    {
        var (client, _) = await SignInAsync();
        _server.Refuse(HttpStatusCode.Conflict, CommonErrorCodes.ConcurrencyConflict);
        _server.Refuse(HttpStatusCode.Conflict, CommonErrorCodes.RuleBroken);

        var refusal = await Assert.ThrowsAsync<DaraApiException>(() => client.SendAsync(HttpMethod.Post, Path, null, Token));

        Assert.True(refusal.Is(CommonErrorCodes.RuleBroken));
        Assert.Equal(2, _server.Tokens.Count);
    }

    public void Dispose() => _folder.Dispose();

    private async Task<(DaraHttpClient Client, ClientSession Session)> SignInAsync()
    {
        var http = new HttpClient(_server) { BaseAddress = new Uri("http://dara.test") };
        var session = new ClientSession(http, new FileClientStateStore(_folder.Path), NullLogger<ClientSession>.Instance);
        Assert.True((await session.LoginAsync("code", Token)).Succeeded);
        return (new DaraHttpClient(http, session), session);
    }

    private sealed class StubServer : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _refusals = new();

        // none for a revoked device
        public string? ValidToken { get; set; } = "access-1";

        public List<string?> Tokens { get; } = [];
        public List<string> Bodies { get; } = [];

        public void Refuse(HttpStatusCode status, string code) => _refusals.Enqueue(Problem(status, code));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path is AuthRoutes.ClientLogin or AuthRoutes.Refresh)
                return ValidToken is null
                    ? Problem(HttpStatusCode.Unauthorized, IdentityErrorCodes.RefreshRevoked)
                    : Ok(new AuthTokensResponse(ValidToken, DateTime.MaxValue, "refresh", DateTime.MaxValue, Guid.NewGuid(), Guid.NewGuid()));

            Tokens.Add(request.Headers.Authorization?.Parameter);
            if (request.Content is not null)
                Bodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            if (Tokens[^1] != ValidToken)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            return _refusals.TryDequeue(out var refusal) ? refusal : new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Ok<T>(T body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

        private static HttpResponseMessage Problem(HttpStatusCode status, string code) =>
            new(status) { Content = JsonContent.Create(new { code }) };
    }
}

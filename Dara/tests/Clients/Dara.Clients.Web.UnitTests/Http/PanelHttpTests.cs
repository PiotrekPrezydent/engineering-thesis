using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Live;
using Dara.Clients.Web.Session;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Dara.Clients.Web.UnitTests.Http;

// for whom the panel calls the server and what it does with a refusal, on the services of the panel and a stub server
public sealed class PanelHttpTests : IAsyncDisposable
{
    private const string Groups = "/groups";

    private static readonly Guid Tablet = Guid.NewGuid();

    private readonly Server _server = new();
    private readonly Navigation _navigation = new();
    private readonly ServiceProvider _services;

    public PanelHttpTests()
    {
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(new HttpClient(_server) { BaseAddress = new Uri(Navigation.Origin) })
            .AddSingleton<NavigationManager>(_navigation)
            .AddSingleton<IJSRuntime>(new EmptyBrowser())
            .AddSingleton<PanelHttp>()
            .AddSingleton<AntiforgeryTokenStore>()
            .AddSingleton<AuthApi>()
            .AddSingleton<AccountApi>()
            .AddSingleton<ClientsApi>()
            .AddSingleton<AccountSession>()
            .AddSingleton<ActingClientState>()
            .AddSingleton<ToastService>()
            .AddSingleton<CrumbNames>()
            .AddSingleton<PanelHubEvents>()
            .AddSingleton<PanelHub>()
            .BuildServiceProvider();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private PanelHttp Http => _services.GetRequiredService<PanelHttp>();
    private ActingClientState Acting => _services.GetRequiredService<ActingClientState>();
    private AccountSession Account => _services.GetRequiredService<AccountSession>();

    [Fact]
    public async Task CallsNameTheClientThePanelActsForUntilItIsItselfAgain()
    {
        await Http.GetAsync<object>(Groups, Token);
        Assert.Null(await Acting.ActAsAsync(Tablet, Token));
        await Http.PostAsync(Groups, new { name = "Room" }, Token);
        Acting.Reset();
        await Http.GetAsync<object>(Groups, Token);

        Assert.Equal([null, Tablet, null], _server.ActAsOf(Groups));
    }

    // a client the panel acts for may not change the account or its clients
    [Theory]
    [InlineData(AccountRoutes.Password)]
    [InlineData(AuthRoutes.Logout)]
    [InlineData(ClientRoutes.RegistrationCodes)]
    [InlineData(ClientRoutes.Prefix)]
    public async Task AccountAndItsClientsAreAlwaysCalledAsThePanelItself(string route)
    {
        await Acting.ActAsAsync(Tablet, Token);

        await Http.PostAsync(route, null, Token);

        Assert.Equal([null], _server.ActAsOf(route));
    }

    [Fact]
    public async Task OneCallMayGoForAnotherClient()
    {
        var phone = Guid.NewGuid();
        await Acting.ActAsAsync(Tablet, Token);

        await Http.GetAsync<object>(Groups, Token, phone);
        await Http.GetAsync<object>(Groups, Token, PanelHttp.MainClient);
        await Http.GetAsync<object>(Groups, Token);

        Assert.Equal([phone, null, Tablet], _server.ActAsOf(Groups));
    }

    [Fact]
    public async Task ClientTheServerRefusesIsNotTaken()
    {
        _server.Answer = _ => Problem(HttpStatusCode.BadRequest, CommonErrorCodes.InvalidActAs);

        var problem = await Acting.ActAsAsync(Tablet, Token);

        Assert.Equal(CommonErrorCodes.InvalidActAs, problem?.Code);
        Assert.Null(Acting.ActingClientId);
    }

    [Theory]
    [InlineData(CommonErrorCodes.ConcurrencyConflict)]
    [InlineData(GroupsErrorCodes.MemberNotReady)]
    [InlineData(PluginsErrorCodes.ClientNotReady)]
    public async Task ConflictThatClearsByItselfIsSentAgainAndOthersAreShown(string code)
    {
        var conflicts = new Queue<HttpResponseMessage?>([Problem(HttpStatusCode.Conflict, code), null]);
        _server.Answer = _ => conflicts.Dequeue();
        Assert.True((await Http.PostAsync(Groups, null, Token)).Ok);
        Assert.Equal(2, _server.ActAsOf(Groups).Count);

        _server.Answer = _ => Problem(HttpStatusCode.Conflict, CommonErrorCodes.RuleBroken);
        Assert.Equal(CommonErrorCodes.RuleBroken, (await Http.PostAsync(Groups, null, Token)).Problem?.Code);
        Assert.Equal(3, _server.ActAsOf(Groups).Count);
    }

    [Fact]
    public async Task SessionThatEndedOnTheServerOpensTheLoginPageWithTheWayBack()
    {
        await Account.EnsureLoadedAsync();
        Assert.NotNull(Account.Current);
        await Acting.ActAsAsync(Tablet, Token);
        _server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await Http.GetAsync<object>(Groups, Token);

        Assert.Null(Account.Current);
        Assert.Null(Acting.ActingClientId);
        Assert.Equal(["login?return=%2Fmy%2Fgroups"], _navigation.Opened);
    }

    [Fact]
    public async Task SigningOutOfASessionThatIsOverAlreadyLeavesNoWayBack()
    {
        await Account.EnsureLoadedAsync();
        _server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Null(await Account.SignOutAsync());

        Assert.Null(Account.Current);
        Assert.Empty(_navigation.Opened);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        return new HttpResponseMessage(status) { Content = JsonContent.Create(new Dictionary<string, string> { [ProblemFields.Code] = code }) };
    }

    // the account with its panel and the tablet; any other route answers 200 without a body
    private sealed class Server : HttpMessageHandler
    {
        private readonly List<(string Path, Guid? ActAs)> _calls = [];

        // null answers as usual
        public Func<HttpRequestMessage, HttpResponseMessage?> Answer { get; set; } = _ => null;

        public IReadOnlyList<Guid?> ActAsOf(string path) => _calls.Where(call => call.Path == path).Select(call => call.ActAs).ToList();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Guid? actAs = request.Headers.TryGetValues(ApiHeaders.ActAs, out var values) ? Guid.Parse(values.Single()) : null;
            _calls.Add((path, actAs));
            return Task.FromResult(Answer(request) ?? path switch
            {
                AccountRoutes.Account => Json(new AccountResponse(Guid.NewGuid(), "ada", "ada@example.com")),
                ClientRoutes.Me => Json(new ClientResponse(actAs ?? Guid.NewGuid(), Guid.NewGuid(), ClientKinds.PluginHost, actAs is null,
                    "client", "Tablet", false, DateTime.UtcNow, null, true)),
                _ => new HttpResponseMessage(HttpStatusCode.OK)
            });
        }

        private static HttpResponseMessage Json<T>(T body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    }

    private sealed class Navigation : NavigationManager
    {
        public const string Origin = "http://dara.test/";

        public Navigation() => Initialize(Origin, Origin + "my/groups");

        public List<string> Opened { get; } = [];

        protected override void NavigateToCore(string uri, NavigationOptions options) => Opened.Add(uri);
    }

    // the storage of the tab, always empty
    private sealed class EmptyBrowser : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }
}

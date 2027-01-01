using System.Net;
using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Session;
using Dara.Clients.Web.UnitTests.Support;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.UnitTests.Http;

// for whom the panel calls the server and what it does with a refusal, on the services of the panel and a stub server
public sealed class PanelHttpTests : IAsyncDisposable
{
    private const string Groups = "/groups";

    private static readonly Guid Tablet = Guid.NewGuid();

    private readonly Panel _panel = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private StubServer Server => _panel.Server;
    private PanelHttp Http => _panel.Http;
    private ActingClientState Acting => _panel.Acting;
    private AccountSession Account => _panel.Account;

    [Fact]
    public async Task CallsNameTheClientThePanelActsForUntilItIsItselfAgain()
    {
        await Http.GetAsync<object>(Groups, Token);
        Assert.Null(await Acting.ActAsAsync(Tablet, Token));
        await Http.PostAsync(Groups, new { name = "Room" }, Token);
        Acting.Reset();
        await Http.GetAsync<object>(Groups, Token);

        Assert.Equal([null, Tablet, null], Server.ActAsOf(Groups));
    }

    // a client the panel acts for may not change the account or its clients
    [Theory]
    [InlineData(AccountRoutes.Password)]
    [InlineData(AuthRoutes.Logout)]
    [InlineData(ClientRoutes.RegistrationCodes)]
    [InlineData(ClientRoutes.Prefix)]
    [InlineData(UserRoutes.Prefix + "/7c9e6679-7425-40de-944b-e07fc1f90ae7/agent-api-keys")]
    public async Task AccountAndItsClientsAreAlwaysCalledAsThePanelItself(string route)
    {
        await Acting.ActAsAsync(Tablet, Token);

        await Http.PostAsync(route, null, Token);

        Assert.Equal([null], Server.ActAsOf(route));
    }

    [Fact]
    public async Task OneCallMayGoForAnotherClient()
    {
        var phone = Guid.NewGuid();
        await Acting.ActAsAsync(Tablet, Token);

        await Http.GetAsync<object>(Groups, Token, phone);
        await Http.GetAsync<object>(Groups, Token, PanelHttp.MainClient);
        await Http.GetAsync<object>(Groups, Token);

        Assert.Equal([phone, null, Tablet], Server.ActAsOf(Groups));
    }

    [Fact]
    public async Task ClientTheServerRefusesIsNotTaken()
    {
        Server.Answer = _ => StubServer.Problem(HttpStatusCode.BadRequest, CommonErrorCodes.InvalidActAs);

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
        var conflicts = new Queue<HttpResponseMessage?>([StubServer.Problem(HttpStatusCode.Conflict, code), null]);
        Server.Answer = _ => conflicts.Dequeue();
        Assert.True((await Http.PostAsync(Groups, null, Token)).Ok);
        Assert.Equal(2, Server.ActAsOf(Groups).Count);

        Server.Answer = _ => StubServer.Problem(HttpStatusCode.Conflict, CommonErrorCodes.RuleBroken);
        Assert.Equal(CommonErrorCodes.RuleBroken, (await Http.PostAsync(Groups, null, Token)).Problem?.Code);
        Assert.Equal(3, Server.ActAsOf(Groups).Count);
    }

    [Fact]
    public async Task SessionThatEndedOnTheServerOpensTheLoginPageWithTheWayBack()
    {
        await Account.EnsureLoadedAsync();
        Assert.NotNull(Account.Current);
        await Acting.ActAsAsync(Tablet, Token);
        Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await Http.GetAsync<object>(Groups, Token);

        Assert.Null(Account.Current);
        Assert.Null(Acting.ActingClientId);
        Assert.Equal(["login?return=%2Fmy%2Fgroups"], _panel.Navigation.Opened);
    }

    [Fact]
    public async Task SigningOutOfASessionThatIsOverAlreadyLeavesNoWayBack()
    {
        await Account.EnsureLoadedAsync();
        Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Null(await Account.SignOutAsync());

        Assert.Null(Account.Current);
        Assert.Empty(_panel.Navigation.Opened);
    }

    public ValueTask DisposeAsync() => _panel.DisposeAsync();
}

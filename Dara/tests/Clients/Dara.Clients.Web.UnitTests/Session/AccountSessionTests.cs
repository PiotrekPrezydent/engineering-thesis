using System.Net;
using Dara.Clients.Web.UnitTests.Support;

namespace Dara.Clients.Web.UnitTests.Session;

// whether somebody is signed in, when the server answers and when it does not
public sealed class AccountSessionTests : IAsyncDisposable
{
    private readonly Panel _panel = new();

    [Fact]
    public async Task ServerThatFailsAtTheStartSaysNothingAboutTheAccount()
    {
        _panel.Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        await _panel.Account.EnsureLoadedAsync();
        Assert.False(_panel.Account.Loaded);
        Assert.Equal(503, _panel.Account.Problem?.Status);

        _panel.Server.Answer = _ => null;
        await _panel.Account.ReloadAsync();

        Assert.True(_panel.Account.Loaded);
        Assert.Equal("ada", _panel.Account.Current?.Login);
        Assert.Null(_panel.Account.Problem);
    }

    [Fact]
    public async Task ServerThatFailsLaterSignsNobodyOut()
    {
        await _panel.Account.EnsureLoadedAsync();
        _panel.Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        await _panel.Account.ReloadAsync();

        Assert.Equal("ada", _panel.Account.Current?.Login);
    }

    [Fact]
    public async Task AnswerWithoutASessionIsNoProblem()
    {
        _panel.Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await _panel.Account.EnsureLoadedAsync();

        Assert.True(_panel.Account.Loaded);
        Assert.Null(_panel.Account.Current);
        Assert.Null(_panel.Account.Problem);
    }

    // the cookie still works, so a login page would lie, for example on a shared computer
    [Fact]
    public async Task SignOutTheServerDidNotCarryOutSignsNobodyOut()
    {
        await _panel.Account.EnsureLoadedAsync();
        _panel.Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var problem = await _panel.Account.SignOutAsync();

        Assert.Equal(503, problem?.Status);
        Assert.Equal("ada", _panel.Account.Current?.Login);
    }

    public ValueTask DisposeAsync() => _panel.DisposeAsync();
}

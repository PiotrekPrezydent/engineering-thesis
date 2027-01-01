using System.Net;
using Dara.Clients.Web.UnitTests.Support;
using Dara.Contracts.Errors;

namespace Dara.Clients.Web.UnitTests.Session;

// the client the panel acts for, kept by the tab over a reload of the page
public sealed class ActingClientStateTests : IAsyncDisposable
{
    private static readonly Guid Tablet = Guid.NewGuid();

    private readonly Panel _panel = new();

    [Fact]
    public async Task ReloadedPageActsForTheSameClient()
    {
        _panel.Tab.ActingClient = Tablet.ToString();

        Assert.Null(await _panel.Acting.RestoreAsync());

        Assert.Equal(Tablet, _panel.Acting.ActingClientId);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task OnlyARefusalForgetsTheClientOfTheTab(HttpStatusCode status, bool isKept)
    {
        _panel.Tab.ActingClient = Tablet.ToString();
        _panel.Server.Answer = _ => status == HttpStatusCode.BadRequest
            ? StubServer.Problem(status, CommonErrorCodes.InvalidActAs)
            : new HttpResponseMessage(status);

        Assert.NotNull(await _panel.Acting.RestoreAsync());

        Assert.Null(_panel.Acting.ActingClientId);
        Assert.Equal(isKept ? Tablet.ToString() : null, _panel.Tab.ActingClient);
    }

    [Fact]
    public async Task NewNameIsShownWithoutConnectingAgain()
    {
        await _panel.Acting.ActAsAsync(Tablet, TestContext.Current.CancellationToken);
        var changes = 0;
        _panel.Acting.Changed += () => changes++;

        _panel.Acting.Rename(Guid.NewGuid(), "Phone");
        Assert.Equal("Tablet", _panel.Acting.ActingClient?.Name);
        _panel.Acting.Rename(Tablet, "Kitchen tablet");

        Assert.Equal("Kitchen tablet", _panel.Acting.ActingClient?.Name);
        Assert.Equal(0, changes);
    }

    public ValueTask DisposeAsync() => _panel.DisposeAsync();
}

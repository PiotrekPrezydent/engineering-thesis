using System.Net;
using Dara.Clients.Web.Live;
using Dara.Clients.Web.UnitTests.Support;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Routes;
using Dara.Testing;

namespace Dara.Clients.Web.UnitTests.Live;

// the loop that keeps the connection of the panel, against a real hub: the signals of a break are lost, so every
// connection tells the pages to read again
public sealed class PanelHubTests : IAsyncLifetime
{
    private static readonly Guid Tablet = Guid.NewGuid();

    private HubServer _server = null!;
    private Panel _panel = null!;
    private int _resyncs;

    public async ValueTask InitializeAsync()
    {
        _server = await HubServer.StartAsync();
        _panel = new Panel(_server.Origin);
        _panel.Hub.Resynced += () => _resyncs++;
    }

    [Fact]
    public async Task BrokenConnectionComesBackAndThePagesReadAgain()
    {
        _panel.Hub.Start();
        await ConnectedAsync([null]);

        _server.Break();

        await ConnectedAsync([null, null]);
    }

    [Fact]
    public async Task HubFollowsTheClientThePanelActsFor()
    {
        _panel.Hub.Start();
        await ConnectedAsync([null]);

        await _panel.Acting.ActAsAsync(Tablet, TestContext.Current.CancellationToken);
        await ConnectedAsync([null, Tablet]);
        _panel.Acting.Reset();

        await ConnectedAsync([null, Tablet, null]);
    }

    [Fact]
    public async Task ClientRefusedMeanwhileGivesWayToTheMainOne()
    {
        await _panel.Acting.ActAsAsync(Tablet, TestContext.Current.CancellationToken);
        _panel.Hub.Start();
        await ConnectedAsync([Tablet]);
        _panel.Server.Answer = request => request.RequestUri!.AbsolutePath == ClientRoutes.Me && request.Headers.Contains(ApiHeaders.ActAs)
            ? StubServer.Problem(HttpStatusCode.BadRequest, CommonErrorCodes.InvalidActAs)
            : null;

        _server.Break();

        await ConnectedAsync([Tablet, null]);
        Assert.Null(_panel.Acting.ActingClientId);
    }

    [Fact]
    public async Task EndedSessionStopsTheLoopUntilTheNextSignIn()
    {
        _panel.Hub.Start();
        await ConnectedAsync([null]);
        _panel.Server.Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        _server.Break();
        await Eventually.WaitUntilAsync(() => _panel.Hub.State == HubState.Disconnected, "the loop ends");
        Assert.Single(_server.ActAs);

        _panel.Server.Answer = _ => null;
        _panel.Hub.Start();

        await ConnectedAsync([null, null]);
    }

    public async ValueTask DisposeAsync()
    {
        await _panel.DisposeAsync();
        await _server.DisposeAsync();
    }

    // the clients of all connections so far, each with its signal to read again; the server notes a connection a moment
    // after the panel has it
    private async Task ConnectedAsync(Guid?[] actAs)
    {
        await Eventually.WaitUntilAsync(
            () => _resyncs == actAs.Length && _server.ActAs.Count == actAs.Length && _panel.Hub.State == HubState.Connected,
            $"connection {actAs.Length} of the panel");

        Assert.Equal(actAs, _server.ActAs);
    }
}

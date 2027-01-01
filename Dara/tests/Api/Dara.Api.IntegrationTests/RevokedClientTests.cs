using System.Net.WebSockets;
using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Hub;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;
using Dara.Testing;

namespace Dara.Api.IntegrationTests;

// a revoked device still has an access token that would be valid for minutes, so the host has to stop it
public class RevokedClientTests(World world)
{
    [Fact]
    public async Task RevokedDeviceLosesAccessAtOnce()
    {
        var (account, phone) = await NewAccountAsync("revoked-at-once");
        (await phone.Caller.GetAsync(GroupRoutes.Groups)).ShouldBe(200);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        (await phone.Caller.GetAsync(GroupRoutes.Groups)).ShouldBe(401);
        (await world.Host.Anonymous.PostAsync(AuthRoutes.Refresh, new RefreshSessionRequest(phone.Tokens.RefreshToken))).ShouldBe(401);
        (await account.Panel.ActingFor(phone.Id).GetAsync(ClientRoutes.Me)).ShouldBe(400, "invalid_act_as");
        // the panel that did it goes on
        (await account.Panel.GetAsync(ClientRoutes.Me)).ShouldBe(200);
    }

    // right after the answer, when the rights of the account on the client may still be there
    [Fact]
    public async Task RevokedDeviceLooksLikeAMissingOne()
    {
        var (account, phone) = await NewAccountAsync("revoked-missing");
        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        var revoked = await account.Panel.GetAsync(ClientRoutes.Client(phone.Id));
        var missing = await account.Panel.GetAsync(ClientRoutes.Client(Guid.NewGuid()));

        revoked.ShouldBe(404, "not_found");
        Assert.Equal(missing.BodyWithoutTraceId(), revoked.BodyWithoutTraceId());
    }

    // only the owner manages a group, so without a new one nobody could remove a member or delete it
    [Fact]
    public async Task GroupsOfARevokedDeviceGoToThePanelOfItsAccount()
    {
        var (account, phone) = await NewAccountAsync("revoked-owner");
        var created = await phone.Caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Home"));
        created.ShouldBe(201);
        var group = created.Read<CreateGroupResponse>();
        (await world.BensPhone.Caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode))).ShouldBe(204);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        // the panel was not in the group before; the changes come through the queues of three modules
        await Eventually.WaitUntilAsync(async () =>
            (await account.Panel.DeleteAsync(GroupRoutes.Member(group.GroupId, world.BensPhone.Id))).Status == 204, "the panel as the owner");
        var kept = await account.Panel.GetAsync<GroupResponse>(GroupRoutes.Group(group.GroupId));
        Assert.Equal(account.PanelId, kept.OwnerId);
        (await account.Panel.DeleteAsync(GroupRoutes.Group(group.GroupId))).ShouldBe(204);
    }

    [Fact]
    public async Task RevokedDeviceStaysOutAfterARestart()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var host = await TestHost.StartAsync(cancellationToken);
        try
        {
            var account = await host.RegisterAccountAsync("dora");
            var lost = await host.RegisterDeviceAsync(account, "Lost phone");
            var kept = await host.RegisterDeviceAsync(account, "Kept phone");
            (await account.Panel.PostAsync(ClientRoutes.Revoke(lost.Id))).ShouldBe(204);

            host = await host.RestartAsync(cancellationToken);

            // the token of the other device proves that the new host still takes the tokens of the old one
            (await (kept.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(200);
            (await (lost.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task RevocationClosesTheConnectionsOfTheDevice()
    {
        var (account, phone) = await NewAccountAsync("revoked-hub");
        await using var own = await HubListener.ConnectAsync(phone.Caller);
        await using var acting = await HubListener.ConnectAsync(account.Panel, actAs: phone.Id);
        await using var ordinary = await HubListener.ConnectAsync(account.Panel);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        await own.WaitUntilClosedAsync();
        await acting.WaitUntilClosedAsync();
        await ordinary.WaitForAsync(new ClientRevokedNotification(phone.Id));
        Assert.True(ordinary.IsOpen);
    }

    // the hub learns about a connection only from its first message. A device that opened the socket before the
    // revocation and speaks after it was not there to be closed, so the hub has to ask about its session again
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectionOpenedBeforeTheRevocationCannotStartAfterIt(bool panelActsForTheDevice)
    {
        var (account, phone) = await NewAccountAsync(panelActsForTheDevice ? "revoked-race-panel" : "revoked-race");
        var other = await world.Host.RegisterDeviceAsync(account, "Other phone");
        await using var panel = await HubListener.ConnectAsync(account.Panel);
        using var socket = await OpenSocketAsync(panelActsForTheDevice ? account.Panel.ActingFor(phone.Id) : phone.Caller);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);
        // the signals go in order, so after this one nothing of the revocation is left to do
        (await account.Panel.PatchAsync(ClientRoutes.Client(other.Id), new RenameClientRequest("Renamed"))).ShouldBe(204);
        await panel.WaitForAsync(new ClientRenamedNotification(other.Id, "Renamed"));

        await socket.SendAsync("{\"protocol\":\"json\",\"version\":1}\u001e"u8.ToArray(), WebSocketMessageType.Text, true, TestContext.Current.CancellationToken);

        await WaitUntilClosedAsync(socket);
    }

    // the same moment with a sign-out, which does not revoke the device
    [Fact]
    public async Task ConnectionOpenedBeforeTheSignOutCannotStartAfterIt()
    {
        var (_, phone) = await NewAccountAsync("signed-out-race");
        using var socket = await OpenSocketAsync(phone.Caller);

        (await phone.Caller.PostAsync(AuthRoutes.Logout)).ShouldBe(204);

        await socket.SendAsync("{\"protocol\":\"json\",\"version\":1}\u001e"u8.ToArray(), WebSocketMessageType.Text, true, TestContext.Current.CancellationToken);
        await WaitUntilClosedAsync(socket);
    }

    private async Task<(Account Account, Device Phone)> NewAccountAsync(string login)
    {
        var account = await world.Host.RegisterAccountAsync(login);
        return (account, await world.Host.RegisterDeviceAsync(account, "Phone"));
    }

    private static async Task<ClientWebSocket> OpenSocketAsync(Caller caller)
    {
        var socket = new ClientWebSocket();
        foreach (var (name, value) in caller.Headers())
            socket.Options.SetRequestHeader(name, value);

        var url = new UriBuilder(caller.Http.BaseAddress!) { Scheme = "ws", Path = HubSettings.Name }.Uri;
        await socket.ConnectAsync(url, TestContext.Current.CancellationToken);
        return socket;
    }

    // pings like a real client: the server drops a quiet socket after 10 s, which would hide a connection nobody closed
    private static async Task WaitUntilClosedAsync(ClientWebSocket socket)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var closed = ReadToTheEndAsync(socket, timeout.Token);
        try
        {
            while (await Task.WhenAny(closed, Task.Delay(HubSettings.ClientKeepAliveInterval, timeout.Token)) != closed)
                await socket.SendAsync("{\"type\":6}\u001e"u8.ToArray(), WebSocketMessageType.Text, true, timeout.Token);

            await closed;
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // aborted without a goodbye, by the server or by the end of the wait
        }

        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
        Assert.False(timeout.IsCancellationRequested, "the hub kept the connection of a device whose session ended");
    }

    private static async Task ReadToTheEndAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[1024];
        while ((await socket.ReceiveAsync(buffer, cancellationToken)).MessageType != WebSocketMessageType.Close)
        {
        }
    }
}

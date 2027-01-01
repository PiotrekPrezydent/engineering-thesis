using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;
using Microsoft.AspNetCore.Http.Connections;

namespace Dara.Api.IntegrationTests;

// who gets which signal, over every way a client can connect
public class HubTests(World world)
{
    public static TheoryData<HttpTransportType> Transports =>
        [HttpTransportType.WebSockets, HttpTransportType.ServerSentEvents, HttpTransportType.LongPolling];

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task PanelGetsTheSignalsOfADeviceOnlyWhileItActsForIt(HttpTransportType transport)
    {
        var account = await world.Host.RegisterAccountAsync($"hub-{transport}".ToLowerInvariant());
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");
        await using var ordinary = await HubListener.ConnectAsync(account.Panel, transport);
        await using var byQuery = await HubListener.ConnectAsync(account.Panel, transport, phone.Id);
        await using var byHeader = await HubListener.ConnectAsync(account.Panel.ActingFor(phone.Id), transport);

        var created = await phone.Caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Trip"));
        var groupCreated = new GroupCreatedNotification(created.Read<CreateGroupResponse>().GroupId, "Trip");
        await byQuery.WaitForAsync(groupCreated);
        await byHeader.WaitForAsync(groupCreated);

        // signals keep their order, so one that comes to every client of the account ends the wait for the other one
        (await account.Panel.PatchAsync(ClientRoutes.Client(phone.Id), new RenameClientRequest("Pocket"))).ShouldBe(204);
        await ordinary.WaitForAsync(new ClientRenamedNotification(phone.Id, "Pocket"));
        Assert.DoesNotContain(groupCreated, ordinary.Signals);
    }

    [Fact]
    public async Task DeviceIsConnectedOnlyThroughItsOwnConnection()
    {
        var account = await world.Host.RegisterAccountAsync("hub-connected");
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");

        await using var acting = await HubListener.ConnectAsync(account.Panel, actAs: phone.Id);
        Assert.False(await IsConnectedAsync(account, phone.Id));
        Assert.True(await IsConnectedAsync(account, account.PanelId));

        await using var own = await HubListener.ConnectAsync(phone.Caller);
        Assert.True(await IsConnectedAsync(account, phone.Id));
    }

    [Fact]
    public async Task SignalsOfAnAccountDoNotReachAnotherOne()
    {
        var account = await world.Host.RegisterAccountAsync("hub-sender");
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");
        var other = await world.Host.RegisterAccountAsync("hub-stranger");
        var otherPhone = await world.Host.RegisterDeviceAsync(other, "Phone");
        await using var own = await HubListener.ConnectAsync(account.Panel);
        await using var foreign = await HubListener.ConnectAsync(other.Panel);

        (await account.Panel.PatchAsync(ClientRoutes.Client(phone.Id), new RenameClientRequest("Mine"))).ShouldBe(204);
        await own.WaitForAsync(new ClientRenamedNotification(phone.Id, "Mine"));
        (await other.Panel.PatchAsync(ClientRoutes.Client(otherPhone.Id), new RenameClientRequest("Theirs"))).ShouldBe(204);
        await foreign.WaitForAsync(new ClientRenamedNotification(otherPhone.Id, "Theirs"));

        Assert.DoesNotContain(new ClientRenamedNotification(phone.Id, "Mine"), foreign.Signals);
    }

    // the panel shows which clients are connected; a second connection of the same client changes nothing
    [Fact]
    public async Task AccountHearsWhenItsClientConnectsAndDisconnects()
    {
        var tablet = await world.Host.RegisterDeviceAsync(world.Anna, "Evening tablet");
        await using var panel = await HubListener.ConnectAsync(world.Anna.Panel);
        await using var foreign = await HubListener.ConnectAsync(world.Ben.Panel);
        var changed = new ClientConnectionChangedNotification(tablet.Id);

        var first = await HubListener.ConnectAsync(tablet.Caller);
        await panel.WaitForAsync(changed);

        var second = await HubListener.ConnectAsync(tablet.Caller);
        await second.DisposeAsync();
        // signals keep their order, so a later one ends the wait
        await using (await HubListener.ConnectAsync(world.AnnasLaptop.Caller))
            await world.Host.RegisterDeviceAsync(world.Anna, "Marker");
        await panel.WaitForAsync<ClientRegisteredNotification>(n => n.Name == "Marker");
        Assert.Single(panel.Signals, s => s.Equals(changed));

        await first.DisposeAsync();
        await Eventually.WaitUntilAsync(() => panel.Signals.Count(s => s.Equals(changed)) == 2, "the signal that the tablet disconnected");
        Assert.DoesNotContain(foreign.Signals, s => s is ClientConnectionChangedNotification n && n.ClientId == tablet.Id);
    }

    // the panel installs a plugin on a device and shows when the device has it, also without acting for the device
    [Fact]
    public async Task PanelHearsThatThePluginsOfADeviceChanged()
    {
        var tablet = await world.Host.RegisterDeviceAsync(world.Anna, "Plugin tablet");
        await using var panel = await HubListener.ConnectAsync(world.Anna.Panel);
        await using var foreign = await HubListener.ConnectAsync(world.Ben.Panel);
        var changed = new ClientPluginsChangedNotification(tablet.Id);

        var installation = await world.Anna.Panel.ActingFor(tablet.Id)
            .CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(world.Ids.Plugin));
        await panel.WaitForAsync(changed);
        var before = panel.Signals.Count(s => s.Equals(changed));

        await tablet.ConfirmAsync(installation.Id);
        await Eventually.WaitUntilAsync(() => panel.Signals.Count(s => s.Equals(changed)) > before, "the signal that the device has the plugin");

        // signals keep their order, so a later one of its own ends the wait
        var last = await world.Ben.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Last"));
        await foreign.WaitForAsync(new GroupCreatedNotification(last.GroupId, "Last"));
        Assert.DoesNotContain(changed, foreign.Signals);
    }

    [Fact]
    public async Task GrantedAndRevokedAccessReachesEveryDeviceOfItsAccountOnly()
    {
        var owner = await world.Host.RegisterAccountAsync("hub-owner");
        var reader = await world.Host.RegisterAccountAsync("hub-reader");
        var phone = await world.Host.RegisterDeviceAsync(reader, "Phone");
        var serverId = (await owner.Panel.CreateAsync<CreatedResponse>(StorageServerRoutes.StorageServers,
            new RegisterStorageServerRequest("Files", MemoryFileStorage.TypeName, "http://hub-owner.example.test", null))).Id;
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        await using var ownerOnline = await HubListener.ConnectAsync(owner.Panel);
        await using var panelOnline = await HubListener.ConnectAsync(reader.Panel);
        await using var phoneOnline = await HubListener.ConnectAsync(phone.Caller);

        var relation = new GrantRelationRequest("storage_server", serverId, "reader", "user", reader.Id);
        (await owner.Panel.PostAsync(AuthorizationRoutes.Relations, relation)).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await owner.Panel.DeleteAsync(AuthorizationRoutes.RevokeRelation("storage_server", serverId, "reader", "user", reader.Id))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        // signals keep their order, so a later one of its own ends the wait of everybody
        foreach (var (caller, listener) in new[] { (owner.Panel, ownerOnline), (reader.Panel, panelOnline), (phone.Caller, phoneOnline) })
        {
            var last = await caller.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Last"));
            await listener.WaitForAsync(new GroupCreatedNotification(last.GroupId, "Last"));
        }

        object[] changes = [new AccessChangedNotification("storage_server", serverId), new AccessChangedNotification("storage_server", serverId)];
        Assert.Equal(changes, phoneOnline.Signals.OfType<AccessChangedNotification>());
        Assert.Equal(changes, panelOnline.Signals.OfType<AccessChangedNotification>());
        Assert.Empty(ownerOnline.Signals.OfType<AccessChangedNotification>());
    }

    // addresses end up in logs of servers and proxies, so a token in one opens nothing
    [Fact]
    public async Task TokenInTheAddressOpensNothing()
    {
        var token = Uri.EscapeDataString(world.CarolsPhone.Tokens.AccessToken);

        (await world.CarolsPhone.Caller.PostAsync("/app/negotiate?negotiateVersion=1")).ShouldBe(200);
        (await world.Host.Anonymous.PostAsync($"/app/negotiate?negotiateVersion=1&access_token={token}")).ShouldBe(401);
        (await world.Host.Anonymous.GetAsync($"{ClientRoutes.Me}?access_token={token}")).ShouldBe(401);
    }

    private static async Task<bool> IsConnectedAsync(Account account, Guid clientId)
    {
        var clients = await account.Panel.GetAsync<ListResponse<ClientResponse>>(ClientRoutes.Clients());
        return clients.Items.Single(c => c.ClientId == clientId).IsConnected;
    }
}

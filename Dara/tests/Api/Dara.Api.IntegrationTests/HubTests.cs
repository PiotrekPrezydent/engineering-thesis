using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;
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

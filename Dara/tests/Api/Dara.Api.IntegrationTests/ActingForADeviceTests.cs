using System.Net.WebSockets;
using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Api.IntegrationTests;

// the panel may work as a device of its own account (X-Act-As) and has only the rights of that device then
public class ActingForADeviceTests(World world)
{
    public static TheoryData<string> SignedInRoutes => ApiRoutes.Names(r => r.Access != Access.Public);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("(own)")]
    public async Task WithoutADevicePanelStaysItself(string? actAs)
    {
        var caller = world.Anna.Panel with { ActAs = actAs == "(own)" ? world.Anna.PanelId.ToString() : actAs };

        var me = await caller.GetAsync<ClientResponse>(ClientRoutes.Me);

        Assert.Equal(world.Anna.PanelId, me.ClientId);
    }

    [Fact]
    public async Task PanelActsAsItsDevice()
    {
        var acting = world.Carol.Panel.ActingFor(world.CarolsPhone.Id);

        Assert.Equal(world.CarolsPhone.Id, (await acting.GetAsync<ClientResponse>(ClientRoutes.Me)).ClientId);

        var created = await acting.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Made for the phone"));
        created.ShouldBe(201);
        var group = await world.CarolsPhone.Caller.GetAsync<GroupResponse>(GroupRoutes.Group(created.Read<CreateGroupResponse>().GroupId));
        Assert.Equal(world.CarolsPhone.Id, group.OwnerId);
    }

    [Theory]
    [MemberData(nameof(SignedInRoutes))]
    public async Task ForeignDeviceIsRefusedOnEveryRoute(string name)
    {
        var answer = await ApiRoutes.Find(name).SendAsync(world.Anna.Panel.ActingFor(world.BensPhone.Id), world.Ids);

        answer.ShouldBe(400, "invalid_act_as");
    }

    // one answer for every reason, so it never says whether a client exists
    [Fact]
    public async Task EveryRefusalLooksTheSame()
    {
        var revoked = await world.Host.RegisterDeviceAsync(world.Carol, "Lost phone");
        (await world.Carol.Panel.PostAsync(ClientRoutes.Revoke(revoked.Id))).ShouldBe(204);

        var phone = world.CarolsPhone.Id;
        var laptop = await world.Host.RegisterDeviceAsync(world.Carol, "Second device");
        Answer[] answers =
        [
            await AskAsync(world.Carol.Panel, world.AnnasPhone.Id.ToString()),
            await AskAsync(world.Carol.Panel, world.Anna.PanelId.ToString()),
            await AskAsync(world.Carol.Panel, revoked.Id.ToString()),
            await AskAsync(world.Carol.Panel, Guid.NewGuid().ToString()),
            await AskAsync(world.Carol.Panel, Guid.Empty.ToString()),
            await AskAsync(world.Carol.Panel, "phone"),
            await AskAsync(world.Carol.Panel, $"{phone},{laptop.Id}"),
            // a device acts for nobody but itself
            await AskAsync(world.CarolsPhone.Caller, laptop.Id.ToString()),
            await AskAsync(world.CarolsPhone.Caller, world.Carol.PanelId.ToString())
        ];

        Assert.All(answers, a => a.ShouldBe(400, "invalid_act_as"));
        Assert.Single(answers.Select(a => a.BodyWithoutTraceId()).Distinct());
    }

    [Fact]
    public async Task WithoutASessionThereIsNobodyToAct()
    {
        (await world.Host.Anonymous.ActingFor(world.CarolsPhone.Id).GetAsync(ClientRoutes.Me)).ShouldBe(401);
    }

    // the account and its clients belong to the panel itself
    [Theory]
    [InlineData("PUT /account/email")]
    [InlineData("PUT /account/password")]
    [InlineData("POST /clients/registration-codes")]
    [InlineData("PATCH /clients/{clientId:guid}")]
    [InlineData("POST /clients/{clientId:guid}/revoke")]
    [InlineData("POST /clients/{clientId:guid}/login-codes")]
    public async Task PanelCannotManageTheAccountWhileItActsForADevice(string name)
    {
        var answer = await ApiRoutes.Find(name).SendAsync(world.Anna.Panel.ActingFor(world.AnnasPhone.Id), world.Ids);

        answer.ShouldBe(403, "forbidden");
    }

    [Fact]
    public async Task PanelCannotRenameItsMainClient()
    {
        (await world.Anna.Panel.PatchAsync(ClientRoutes.Client(world.Anna.PanelId), new RenameClientRequest("Main"))).ShouldBe(403, "forbidden");
    }

    // the address of the WebSocket is checked by itself: an honest negotiation does not carry over
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignDeviceIsRefusedOnTheWebSocketItself(bool foreign)
    {
        var negotiated = await world.Carol.Panel.PostAsync("/app/negotiate?negotiateVersion=1");
        negotiated.ShouldBe(200);
        var token = negotiated.Field("connectionToken")!;
        var client = foreign ? world.AnnasPhone.Id : world.CarolsPhone.Id;

        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        foreach (var (name, value) in world.Carol.Panel.Headers())
            socket.Options.SetRequestHeader(name, value);
        var url = new UriBuilder(world.Host.Http.BaseAddress!) { Scheme = "ws", Path = "/app", Query = $"id={Uri.EscapeDataString(token)}&actAs={client}" }.Uri;
        var connecting = socket.ConnectAsync(url, TestContext.Current.CancellationToken);

        if (foreign)
        {
            await Assert.ThrowsAsync<WebSocketException>(() => connecting);
            Assert.Equal(400, (int)socket.HttpStatusCode);
        }
        else
        {
            await connecting;
            Assert.Equal(WebSocketState.Open, socket.State);
        }
    }

    private static Task<Answer> AskAsync(Caller caller, string actAs) => (caller with { ActAs = actAs }).GetAsync(ClientRoutes.Me);
}

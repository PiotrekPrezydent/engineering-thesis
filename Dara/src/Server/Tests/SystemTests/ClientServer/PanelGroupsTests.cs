using System.Net.Http.Json;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts.Clients;
using Dara.Shared.Contracts.Groups;
using Dara.Shared.Contracts.Notifications;

namespace Dara.Server.SystemTests.ClientServer;

// groups and the group chat on behalf of a client of the account: the panel reads the groups of the client and writes
// in them as the client
public class PanelGroupsTests
{
    [Fact]
    public async Task ThePanelReadsAndWritesOnlyForLiveClientsOfItsAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var mine = await host.ConnectAsync("pg-owner", cancellationToken);
        var other = await host.ConnectAsync("pg-stranger", cancellationToken);
        var spare = await host.ConnectAnotherClientAsync(mine, cancellationToken);
        var panel = await host.PanelOfAsync(mine);
        var group = await host.CreateGroupAsync(other, "foreign");

        var foreignList = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.ClientGroupsOf(other.ClientId)));
        var foreignSend = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, GroupRoutes.MessagesOf(other.ClientId, group.GroupId),
            new SendGroupMessageRequest("hi")));
        await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, ClientRoutes.Revoke(spare.ClientId)), "revoke");
        var revokedList = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.ClientGroupsOf(spare.ClientId)));
        var revokedSend = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, GroupRoutes.MessagesOf(spare.ClientId, group.GroupId),
            new SendGroupMessageRequest("hi")));

        Assert.Equal((404, ClientErrorCodes.ClientNotFound), (foreignList.Status, foreignList.Code));
        Assert.Equal((404, ClientErrorCodes.ClientNotFound), (foreignSend.Status, foreignSend.Code));
        Assert.Equal((409, ClientErrorCodes.ClientRevoked), (revokedList.Status, revokedList.Code));
        Assert.Equal((409, ClientErrorCodes.ClientRevoked), (revokedSend.Status, revokedSend.Code));
    }

    [Fact]
    public async Task ANonMemberIsRefusedAndAnUnknownGroupIsNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var owner = await host.ConnectAsync("pg-closed-owner", cancellationToken);
        var outsider = await host.ConnectAsync("pg-outsider", cancellationToken);
        var group = await host.CreateGroupAsync(owner, "closed");
        var panel = await host.PanelOfAsync(outsider);

        var details = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.GroupOf(outsider.ClientId, group.GroupId)));
        var messages = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.MessagesOf(outsider.ClientId, group.GroupId)));
        var send = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Post, GroupRoutes.MessagesOf(outsider.ClientId, group.GroupId),
            new SendGroupMessageRequest("let me in")));
        var unknown = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.GroupOf(outsider.ClientId, Guid.NewGuid())));
        var unknownMessages = await PanelTestClient.ProblemAsync(await panel.SendAsync(HttpMethod.Get, GroupRoutes.MessagesOf(outsider.ClientId, Guid.NewGuid())));

        Assert.Equal((403, "forbidden", "OnlyActualGroupMemberCanReadGroupRule"), (details.Status, details.Code, details.Rule));
        Assert.Equal((403, "forbidden", "OnlyActualGroupMemberCanReadGroupRule"), (messages.Status, messages.Code, messages.Rule));
        Assert.Equal((403, "forbidden", "OnlyActualGroupMemberCanSendMessageRule"), (send.Status, send.Code, send.Rule));
        Assert.Equal((404, "not_found"), (unknown.Status, unknown.Code));
        Assert.Equal((404, "not_found"), (unknownMessages.Status, unknownMessages.Code));
    }

    [Fact]
    public async Task OnlyTheOwnerSeesTheJoinCodeAndTheListShowsOwnershipAndSize()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var owner = await host.ConnectAsync("pg-code-owner", cancellationToken);
        var member = await host.ConnectAsync("pg-code-member", cancellationToken);
        var group = await host.CreateGroupAsync(owner, "coded", member);
        await host.CreateGroupAsync(member, "alpha");
        var ownerPanel = await host.PanelOfAsync(owner);
        var memberPanel = await host.PanelOfAsync(member);

        var asOwner = await ReadAsync<GroupDetailsResponse>(ownerPanel, GroupRoutes.GroupOf(owner.ClientId, group.GroupId));
        var asMember = await ReadAsync<GroupDetailsResponse>(memberPanel, GroupRoutes.GroupOf(member.ClientId, group.GroupId));
        var ownerList = await ReadAsync<List<GroupSummaryResponse>>(ownerPanel, GroupRoutes.ClientGroupsOf(owner.ClientId));
        var memberList = await ReadAsync<List<GroupSummaryResponse>>(memberPanel, GroupRoutes.ClientGroupsOf(member.ClientId));

        Assert.Equal(group.JoinCode, asOwner.JoinCode);
        Assert.True(asOwner.IsOwner);
        Assert.Null(asMember.JoinCode);
        Assert.False(asMember.IsOwner);
        Assert.Equal(owner.ClientId, asMember.OwnerId);
        Assert.Equal(2, asMember.Members.Count);
        Assert.Equal(owner.ClientId, Assert.Single(asMember.Members, m => m.IsOwner).MemberId);
        Assert.All(asMember.Members, m => Assert.False(m.IsRevoked));

        var coded = Assert.Single(ownerList);
        Assert.Equal(("coded", true, 2), (coded.Name, coded.IsOwner, coded.MemberCount));
        Assert.Equal(["alpha", "coded"], memberList.Select(g => g.Name));
        Assert.Equal([(true, 1), (false, 2)], memberList.Select(g => (g.IsOwner, g.MemberCount)));
    }

    [Fact]
    public async Task AMessageFromThePanelIsListedAndReachesTheOtherMembers()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var owner = await host.ConnectAsync("pg-chat-owner", cancellationToken);
        var member = await host.ConnectAsync("pg-chat-member", cancellationToken);
        var group = await host.CreateGroupAsync(owner, "chat", member);
        await host.RenameClientAsync(member, "Writer");
        var memberPanel = await host.PanelOfAsync(member);
        var path = GroupRoutes.MessagesOf(member.ClientId, group.GroupId);

        await AppHubTestHost.EnsureAsync(await memberPanel.SendAsync(HttpMethod.Post, path, new SendGroupMessageRequest("hello from the panel")), "message");

        var received = await owner.Events.WaitForAsync<GroupMessageReceivedNotification>(m => m.Message == "hello from the panel", "message at the owner");
        Assert.Equal((group.GroupId, member.ClientId), (received.GroupId, received.MessageAuthorId));
        // the name of the author comes from the members mirror, which follows the rename asynchronously
        await ModulesHost.WaitUntilAsync(async () => (await ReadAsync<List<GroupMessageResponse>>(memberPanel, path)).Any(m => m.AuthorName == "Writer"), "author name");
        var message = Assert.Single(await ReadAsync<List<GroupMessageResponse>>(memberPanel, path));
        Assert.Equal(("hello from the panel", member.ClientId, "Writer", received.MessageId), (message.Content, message.AuthorId, message.AuthorName, message.MessageId));
        Assert.True(message.SentAt > DateTime.UtcNow.AddMinutes(-5));
    }

    [Fact]
    public async Task OnlyTheNewestFiftyMessagesAreListedOldestFirst()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var owner = await host.ConnectAsync("pg-flood-owner", cancellationToken);
        var group = await host.CreateGroupAsync(owner, "flood");
        var panel = await host.PanelOfAsync(owner);
        var path = GroupRoutes.MessagesOf(owner.ClientId, group.GroupId);

        for (var i = 1; i <= 53; i++)
            await AppHubTestHost.EnsureAsync(await panel.SendAsync(HttpMethod.Post, path, new SendGroupMessageRequest($"m{i}")), $"message {i}");

        var messages = await ReadAsync<List<GroupMessageResponse>>(panel, path);

        Assert.Equal(Enumerable.Range(4, 50).Select(i => $"m{i}"), messages.Select(m => m.Content));
    }

    private static async Task<T> ReadAsync<T>(PanelTestClient panel, string path)
    {
        var response = await panel.SendAsync(HttpMethod.Get, path);
        await AppHubTestHost.EnsureAsync(response, path);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}

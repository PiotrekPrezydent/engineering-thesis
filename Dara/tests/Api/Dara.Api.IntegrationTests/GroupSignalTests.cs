using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Notifications;

namespace Dara.Api.IntegrationTests;

// the members of a group hear about its changes, and the one who goes away hears that too
public class GroupSignalTests(World world)
{
    [Fact]
    public async Task ChangesOfAGroupReachItsMembersOnly()
    {
        var account = await world.Host.RegisterAccountAsync("group-signals");
        var owner = account.Panel;
        var stays = await world.Host.RegisterDeviceAsync(account, "Stays");
        var leaves = await world.Host.RegisterDeviceAsync(account, "Leaves");
        var removed = await world.Host.RegisterDeviceAsync(account, "Removed");
        var outside = await world.Host.RegisterDeviceAsync(account, "Outside");
        await using var ownerOnline = await HubListener.ConnectAsync(owner);
        await using var staysOnline = await HubListener.ConnectAsync(stays.Caller);
        await using var leavesOnline = await HubListener.ConnectAsync(leaves.Caller);
        await using var removedOnline = await HubListener.ConnectAsync(removed.Caller);
        await using var outsideOnline = await HubListener.ConnectAsync(outside.Caller);

        var group = await owner.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Trip"));
        foreach (var device in new[] { stays, leaves, removed })
            (await device.Caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        var configuration = await owner.CreateAsync<AddAgentConfigurationResponse>(AgentOwnerRoutes.AgentConfigurations(account.Id),
            new SaveAgentConfigurationRequest("Agent", ScriptModel.Name, ScriptModel.Name, null, null, ""));
        (await owner.PutAsync(GroupRoutes.Agent(group.GroupId), new ChooseGroupAgentRequest(configuration.AgentConfigurationId))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await leaves.Caller.PostAsync(GroupRoutes.Leave(group.GroupId))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await owner.DeleteAsync(GroupRoutes.Member(group.GroupId, removed.Id))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await owner.PatchAsync(GroupRoutes.Group(group.GroupId), new RenameGroupRequest("Trip home"))).ShouldBe(204);
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        (await owner.DeleteAsync(GroupRoutes.Group(group.GroupId))).ShouldBe(204);

        // signals keep their order, so a later one of its own ends the wait of everybody
        await world.Host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        foreach (var (caller, listener) in new[]
                 {
                     (owner, ownerOnline), (stays.Caller, staysOnline), (leaves.Caller, leavesOnline), (removed.Caller, removedOnline), (outside.Caller, outsideOnline)
                 })
        {
            var last = await caller.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Last"));
            await listener.WaitForAsync(new GroupCreatedNotification(last.GroupId, "Last"));
        }

        object staysJoined = Changed(stays, GroupMemberChanges.Joined), leavesJoined = Changed(leaves, GroupMemberChanges.Joined),
            removedJoined = Changed(removed, GroupMemberChanges.Joined), agent = new GroupAgentChangedNotification(group.GroupId), left = Changed(leaves, GroupMemberChanges.Left),
            thrownOut = Changed(removed, GroupMemberChanges.Removed), renamed = new GroupDetailsChangedNotification(group.GroupId), deleted = new GroupDeletedNotification(group.GroupId);
        ShouldHaveHeard(ownerOnline, staysJoined, leavesJoined, removedJoined, agent, left, thrownOut, renamed, deleted);
        ShouldHaveHeard(staysOnline, staysJoined, leavesJoined, removedJoined, agent, left, thrownOut, renamed, deleted);
        ShouldHaveHeard(leavesOnline, leavesJoined, removedJoined, agent, left);
        ShouldHaveHeard(removedOnline, removedJoined, agent, left, thrownOut);
        ShouldHaveHeard(outsideOnline);

        GroupMembersChangedNotification Changed(Device member, string change) => new(group.GroupId, member.Id, change);
    }

    private static void ShouldHaveHeard(HubListener listener, params object[] signals)
    {
        Assert.Equal(signals, listener.Signals.Where(s => s is GroupMembersChangedNotification or GroupDetailsChangedNotification or GroupAgentChangedNotification or GroupDeletedNotification));
    }
}

using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups.Rules;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// who is in a group and who sees it, from its first member to its end; the phone owns "Home", the laptop is a member and the
// stranger is outside
public class GroupMembershipTests
{
    [Fact]
    public async Task NewGroupBelongsToItsCreatorAndOnlyItSeesTheCode()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        var owners = (await scenario.GetGroupAsync(host, scenario.PhoneId))!;
        var members = (await scenario.GetGroupAsync(host, scenario.LaptopId))!;

        Assert.Equal(("Home", scenario.PhoneId, "Bob-Phone", true, scenario.JoinCode), (owners.Name, owners.OwnerId, owners.OwnerName, owners.IsOwner, owners.JoinCode));
        Assert.Equal(("Home", scenario.PhoneId, "Bob-Phone", false, null), (members.Name, members.OwnerId, members.OwnerName, members.IsOwner, members.JoinCode));
        // the owner first, although the laptop comes earlier by name
        GroupMemberDto[] expected =
        [
            new(scenario.PhoneId, "Bob-Phone", "PluginHost", false, true, 2, true),
            new(scenario.LaptopId, "Bob-Laptop", "PluginHost", false, false, 1, true)
        ];
        Assert.Equal(expected, owners.Members);
        Assert.Equal(expected, members.Members);
    }

    [Fact]
    public async Task ClientSeesOnlyItsOwnGroupsByName()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var garage = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.StrangerId, "Garage"));

        await host.ExecuteAsync(new JoinGroupCommand(garage.GroupId, scenario.LaptopId, garage.JoinCode));

        MemberGroupDto home = new(scenario.GroupId, "Home", scenario.PhoneId, "Bob-Phone", false, 2);
        MemberGroupDto borrowed = new(garage.GroupId, "Garage", scenario.StrangerId, "Eve-Phone", false, 2);
        Assert.Equal([borrowed, home], await scenario.GetGroupsAsync(host, scenario.LaptopId));
        Assert.Equal([home with { IsOwner = true }], await scenario.GetGroupsAsync(host, scenario.PhoneId));
        Assert.Equal([borrowed with { IsOwner = true }], await scenario.GetGroupsAsync(host, scenario.StrangerId));
    }

    [Fact]
    public async Task NewNameIsSeenByEveryMember()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new RenameGroupCommand(scenario.GroupId, scenario.PhoneId, " Office "));

        Assert.Equal("Office", (await scenario.GetGroupAsync(host, scenario.LaptopId))!.Name);
        Assert.Equal("Office", Assert.Single(await scenario.GetGroupsAsync(host, scenario.LaptopId)).Name);
        Assert.Equal("Office", Assert.Single(await scenario.GetGroupsAsync(host, scenario.PhoneId)).Name);
    }

    [Fact]
    public async Task OnlyTheCodeOfTheGroupLetsAClientInAndOnlyOnce()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<ProvidedGroupJoiningCodeMustBeValidRule>(() =>
            host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.StrangerId, "WRONGCODE")));
        Assert.Empty(await scenario.GetGroupsAsync(host, scenario.StrangerId));

        await scenario.JoinAsync(host, scenario.StrangerId);
        await AssertBrokenAsync<GroupMemberCannotBeAddedTwiceRule>(() => scenario.JoinAsync(host, scenario.StrangerId));
        Assert.Equal(3, (await scenario.GetGroupAsync(host, scenario.StrangerId))!.Members.Count);
    }

    [Fact]
    public async Task NewCodeWorksInsteadOfTheOldOne()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        var created = await RegenerateAsync(host, scenario, null);

        Assert.Null(created.ExpiresAt);
        await AssertBrokenAsync<ProvidedGroupJoiningCodeMustBeValidRule>(() => scenario.JoinAsync(host, scenario.StrangerId));
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.StrangerId, created.JoinCode));
        Assert.Single(await scenario.GetGroupsAsync(host, scenario.StrangerId));
    }

    // a date without a zone is already utc, a local one is moved to it
    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task CodeExpiresAtTheGivenMomentShownInUtc(DateTimeKind kind)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var utc = new DateTime(2099, 7, 1, 12, 30, 0, DateTimeKind.Utc);
        Assert.SkipWhen(kind == DateTimeKind.Local && TimeZoneInfo.Local.GetUtcOffset(utc) == TimeSpan.Zero, "local time is utc here");
        var given = kind == DateTimeKind.Local ? utc.ToLocalTime() : DateTime.SpecifyKind(utc, kind);

        var created = await RegenerateAsync(host, scenario, given);

        Assert.Equal((utc, DateTimeKind.Utc), (created.ExpiresAt!.Value, created.ExpiresAt.Value.Kind));
        Assert.Equal(utc, (await scenario.GetGroupAsync(host, scenario.PhoneId))!.JoinCodeExpiresAt);
        Assert.Null((await scenario.GetGroupAsync(host, scenario.LaptopId))!.JoinCodeExpiresAt);
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.StrangerId, created.JoinCode));
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task CodeThatWouldBeExpiredIsRefusedAndTheOldOneStays(DateTimeKind kind)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<JoinCodeMustExpireInFutureRule>(() =>
            RegenerateAsync(host, scenario, new DateTime(2020, 7, 1, 12, 30, 0, kind)));

        await scenario.JoinAsync(host, scenario.StrangerId);
        Assert.Single(await scenario.GetGroupsAsync(host, scenario.StrangerId));
    }

    [Fact]
    public async Task MemberWhoLeavesLosesTheGroupAndTheOthersStay()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));

        await AssertOutsideAsync(host, scenario, scenario.LaptopId);
        await AssertBrokenAsync<NonActualMemberCannotLeaveGroupRule>(() =>
            host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId)));
    }

    [Fact]
    public async Task OwnerLeavesOnlyAnEmptyGroupAndTheGroupEnds()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<OwnerCannotLeaveNonEmptyGroupRule>(() =>
            host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.PhoneId)));
        Assert.Equal(2, (await scenario.GetGroupAsync(host, scenario.PhoneId))!.Members.Count);

        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));
        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.PhoneId));

        await AssertGoneAsync(host, scenario);
    }

    [Fact]
    public async Task RemovedMemberIsOutsideAndANewCodeKeepsItThere()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId));

        await AssertOutsideAsync(host, scenario, scenario.LaptopId);
        await AssertBrokenAsync<NonActualMemberCannotLeaveGroupRule>(() =>
            host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId)));

        await RegenerateAsync(host, scenario, null);
        await AssertBrokenAsync<ProvidedGroupJoiningCodeMustBeValidRule>(() => scenario.JoinAsync(host, scenario.LaptopId));
        Assert.Empty(await scenario.GetGroupsAsync(host, scenario.LaptopId));
    }

    [Fact]
    public async Task OwnerCannotBeRemoved()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await AssertBrokenAsync<OwnerCannotBeRemovedRule>(() =>
            host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.PhoneId)));

        Assert.Equal([scenario.PhoneId, scenario.LaptopId], (await scenario.GetGroupAsync(host, scenario.PhoneId))!.Members.Select(m => m.MemberId));
    }

    [Fact]
    public async Task DeletedGroupIsGoneForEveryone()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));

        await AssertGoneAsync(host, scenario);
    }

    private static Task<RegenerateJoinCodeResult> RegenerateAsync(GroupsModuleHost host, PlanningScenario scenario, DateTime? expiresAt) =>
        host.ExecuteAsync<RegenerateJoinCodeCommand, RegenerateJoinCodeResult>(new RegenerateJoinCodeCommand(scenario.GroupId, scenario.PhoneId, expiresAt));

    // the owner is alone in the group now
    private static async Task AssertOutsideAsync(GroupsModuleHost host, PlanningScenario scenario, Guid memberId)
    {
        Assert.Empty(await scenario.GetGroupsAsync(host, memberId));
        Assert.Equal([scenario.PhoneId], (await scenario.GetGroupAsync(host, scenario.PhoneId))!.Members.Select(m => m.MemberId));
        Assert.Equal(1, Assert.Single(await scenario.GetGroupsAsync(host, scenario.PhoneId)).MemberCount);
        await AssertBrokenAsync<OnlyActualGroupMemberCanSendMessageRule>(() => scenario.SendAsync(host, memberId, MessageChannel.Chat, "still here?"));
    }

    private static async Task AssertGoneAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        foreach (var memberId in new[] { scenario.PhoneId, scenario.LaptopId })
        {
            Assert.Null(await scenario.GetGroupAsync(host, memberId));
            Assert.Empty(await scenario.GetGroupsAsync(host, memberId));
        }

        await Assert.ThrowsAsync<EntityNotFoundException>(() => scenario.JoinAsync(host, scenario.StrangerId));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "anyone?"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => host.ExecuteAsync(new RenameGroupCommand(scenario.GroupId, scenario.PhoneId, "Back")));
    }
}

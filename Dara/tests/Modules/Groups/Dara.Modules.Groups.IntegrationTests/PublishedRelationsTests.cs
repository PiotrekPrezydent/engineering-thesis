using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;
using static Dara.BuildingBlocks.Integration.AccessControl.RelationChangeKind;

namespace Dara.Modules.Groups.IntegrationTests;

// authorization builds the rights to a group, a run and a call only from these relations, so the names are written out here
// and not taken from the module. A client is a member here
public class PublishedRelationsTests
{
    [Fact]
    public async Task GroupTellsWhoOwnsItAndWhoIsIn()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);

        var scenario = await PlanningScenario.CreateAsync(host);

        AssertSame(
        [
            new(Add, "group", scenario.GroupId, "owner", "member", scenario.PhoneId),
            new(Add, "group", scenario.GroupId, "member", "member", scenario.PhoneId),
            new(Add, "group", scenario.GroupId, "member", "member", scenario.LaptopId)
        ], await ReadChangesAsync(host));

        // a new name changes no rights
        await host.ExecuteAsync(new RenameGroupCommand(scenario.GroupId, scenario.PhoneId, "Office"));
        Assert.Equal(3, (await ReadChangesAsync(host)).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MemberWhoIsNoLongerInTheGroupLosesItsRelation(bool leaves)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var before = (await ReadChangesAsync(host)).Count;

        if (leaves)
            await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));
        else
            await host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId));

        AssertSame([new(Remove, "group", scenario.GroupId, "member", "member", scenario.LaptopId)], (await ReadChangesAsync(host)).Skip(before));
    }

    // authorization drops a change with a lower number than the last one, so a joining that comes late gives no rights back
    [Fact]
    public async Task LeavingHasAHigherNumberThanTheJoiningBeforeIt()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);

        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));

        await host.WaitForEmptyQueuesAsync();
        Assert.True(NumberOf(Add) < NumberOf(Remove));

        long NumberOf(RelationChangeKind kind) => host.Published.Of<RelationTuplesChangedIntegrationEvent>()
            .Single(e => e.Changes.Contains(new(kind, "group", scenario.GroupId, "member", "member", scenario.LaptopId))).SourceSequence;
    }

    [Fact]
    public async Task DeletedGroupLosesAllItsRelations()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host);
        var before = (await ReadChangesAsync(host)).Count;

        await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));

        AssertSame([new(RemoveObject, "group", scenario.GroupId)], (await ReadChangesAsync(host)).Skip(before));
    }

    [Fact]
    public async Task RunTellsItsGroupItsAuthorAndItsParticipants()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var before = (await ReadChangesAsync(host)).Count;

        var runId = await scenario.PlanAsync(host, authorId: scenario.LaptopId);

        AssertSame(
        [
            new(Add, "agent_run", runId, "parent", "group", scenario.GroupId),
            new(Add, "agent_run", runId, "author", "member", scenario.LaptopId),
            new(Add, "agent_run", runId, "participant", "member", scenario.PhoneId),
            new(Add, "agent_run", runId, "participant", "member", scenario.LaptopId)
        ], (await ReadChangesAsync(host)).Skip(before));
    }

    [Fact]
    public async Task CallTellsItsRunAndTheDeviceThatDoesIt()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host);
        var before = (await ReadChangesAsync(host)).Count;

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));

        // only the first step has a call, the others wait for its result
        var changes = (await ReadChangesAsync(host)).Skip(before).ToList();
        var callId = (await PlanningScenario.GetRunAsync(host, runId)).Steps[0].ToolCallId;
        AssertSame(
        [
            new(Add, "member_tool_call", callId, "executor", "member", scenario.LaptopId),
            new(Add, "member_tool_call", callId, "parent", "agent_run", runId)
        ], changes);
    }

    // the order inside one moment means nothing
    private static void AssertSame(IEnumerable<RelationChange> expected, IEnumerable<RelationChange> actual) =>
        Assert.Equal(expected.OrderBy(c => c.ToString()), actual.OrderBy(c => c.ToString()));

    private static async Task<List<RelationChange>> ReadChangesAsync(GroupsModuleHost host)
    {
        await host.WaitForEmptyQueuesAsync();
        return host.Published.Of<RelationTuplesChangedIntegrationEvent>().SelectMany(e => e.Changes).ToList();
    }
}

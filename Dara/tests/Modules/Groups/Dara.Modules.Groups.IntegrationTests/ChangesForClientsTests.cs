using Dara.BuildingBlocks.Integration;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.GroupMessages;
using Dara.Modules.Groups.Integration.Groups;
using Dara.Modules.Identity.Integration.Clients;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// what the clients of a group are told and which of them; the host only passes these events on to the addressees in them
public class ChangesForClientsTests
{
    [Fact]
    public async Task EveryMemberLearnsWhoJoinedLeftAndWasRemoved()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);

        await scenario.JoinAsync(host, scenario.StrangerId);
        await host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));
        await host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.StrangerId));

        var created = await SingleAsync<GroupCreatedIntegrationEvent>(host);
        Assert.Equal((scenario.GroupId, scenario.PhoneId, "Home"), (created.GroupId, created.OwnerId, created.Name));

        // the new member is told too, the one who is gone only by its own event
        var joined = host.Published.Of<MemberJoinedGroupIntegrationEvent>().Single(e => e.MemberId == scenario.StrangerId);
        AssertFor([scenario.PhoneId, scenario.LaptopId, scenario.StrangerId], joined.MemberIds);
        var left = await SingleAsync<MemberLeftGroupIntegrationEvent>(host);
        Assert.Equal((scenario.GroupId, scenario.LaptopId), (left.GroupId, left.MemberId));
        AssertFor([scenario.PhoneId, scenario.StrangerId], left.MemberIds);
        var removed = await SingleAsync<MemberRemovedFromGroupIntegrationEvent>(host);
        Assert.Equal((scenario.GroupId, scenario.StrangerId), (removed.GroupId, removed.MemberId));
        AssertFor([scenario.PhoneId], removed.MemberIds);
    }

    // the owner in the group is gone, the panel of its account takes over
    [Fact]
    public async Task EveryMemberLearnsAboutTheNewNameAndTheNewOwner()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);

        await host.ExecuteAsync(new RenameGroupCommand(scenario.GroupId, scenario.PhoneId, "Garden"));
        var renamed = await SingleAsync<GroupDetailsChangedIntegrationEvent>(host);
        await host.EventBus.PublishAsync(new ClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.PhoneId, scenario.BobId,
            "PluginHost", scenario.LaptopId));
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal(scenario.GroupId, renamed.GroupId);
        AssertFor([scenario.PhoneId, scenario.LaptopId], renamed.MemberIds);
        var handedOver = host.Published.Of<GroupDetailsChangedIntegrationEvent>().Last();
        Assert.Equal((2, scenario.GroupId), (host.Published.Of<GroupDetailsChangedIntegrationEvent>().Count(), handedOver.GroupId));
        AssertFor([scenario.PhoneId, scenario.LaptopId], handedOver.MemberIds);
    }

    [Fact]
    public async Task EveryMemberLearnsAboutTheNewAgentAndTheEndOfTheGroup()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var scenario = await PlanningScenario.CreateAsync(host, withAgent: false);
        Assert.Empty(host.Published.Of<GroupAgentChangedIntegrationEvent>());

        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, scenario.ConfigurationId));
        await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));

        var changed = await SingleAsync<GroupAgentChangedIntegrationEvent>(host);
        Assert.Equal(scenario.GroupId, changed.GroupId);
        AssertFor([scenario.PhoneId, scenario.LaptopId], changed.MemberIds);
        var deleted = await SingleAsync<GroupDeletedIntegrationEvent>(host);
        Assert.Equal(scenario.GroupId, deleted.GroupId);
        AssertFor([scenario.PhoneId, scenario.LaptopId], deleted.MemberIds);
    }

    [Fact]
    public async Task EveryMemberGetsEachMessageWithItsContent()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("Hi Bob"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var chat = await scenario.SendAsync(host, scenario.LaptopId, MessageChannel.Chat, "hello people");
        await host.WaitForEmptyQueuesAsync();
        var prompt = await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Agent, "hello agent");
        await host.WaitForEmptyQueuesAsync();

        var messages = host.Published.Of<GroupMessageSentIntegrationEvent>().ToList();
        Assert.Equal(
        [
            ("Chat", new MessageAuthorData("Member", scenario.LaptopId, "Bob-Laptop"), new MessageContentData("MemberJoined", null, scenario.LaptopId, null, null), null),
            ("Chat", new MessageAuthorData("Member", scenario.LaptopId, "Bob-Laptop"), new MessageContentData("Text", "hello people", null, null, null), null),
            ("Agent", new MessageAuthorData("Member", scenario.PhoneId, "Bob-Phone"), new MessageContentData("Text", "hello agent", null, null, null), prompt.AgentRunId),
            ("Agent", new MessageAuthorData("Agent", null, PlanningScenario.ModelName), new MessageContentData("Text", "Hi Bob", null, null, null), null)
        ], messages.Select(m => (m.Channel, m.Author, m.Content, m.AgentRunId)));
        Assert.Equal((chat.MessageId, prompt.MessageId), (messages[1].MessageId, messages[2].MessageId));
        Assert.All(messages, m => Assert.Equal(scenario.GroupId, m.GroupId));
        Assert.All(messages, m => AssertFor([scenario.PhoneId, scenario.LaptopId], m.MemberIds));
    }

    [Fact]
    public async Task ParticipantsFollowTheRunAndItsSteps()
    {
        await using var run = await PlannedRun.CreateAsync();
        var (host, scenario) = (run.Host, run.Scenario);

        await host.ExecuteAsync(new ApproveExecutionPlanCommand(run.Id, scenario.PhoneId));
        var call = await run.WaitForCallAsync(scenario.LaptopId, "Camera.TakePhoto");
        await host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, scenario.LaptopId, true, "\"photo\"", null));
        await run.WaitForCallAsync(scenario.PhoneId, "Photos.GetFolder");
        await host.WaitForEmptyQueuesAsync();

        var started = await SingleAsync<AgentRunStartedIntegrationEvent>(host);
        Assert.Equal((run.Id, scenario.GroupId, scenario.PhoneId), (started.AgentRunId, started.GroupId, started.AuthorId));
        AssertFor([scenario.PhoneId, scenario.LaptopId], started.ParticipantIds);
        var executing = host.Published.Of<AgentRunStatusChangedIntegrationEvent>().Single(e => e.Status == "Executing");
        Assert.Equal((run.Id, scenario.PhoneId), (executing.AgentRunId, executing.AuthorId));
        AssertFor([scenario.PhoneId, scenario.LaptopId], executing.ParticipantIds);

        var steps = host.Published.Of<PlanStepStatusChangedIntegrationEvent>().ToList();
        Assert.Equal([(1, "Requested"), (1, "Completed"), (2, "Requested")], steps.Select(s => (s.Number, s.Status)));
        Assert.All(steps, s => Assert.Equal((run.Id, scenario.PhoneId), (s.AgentRunId, s.AuthorId)));
        Assert.All(steps, s => AssertFor([scenario.PhoneId, scenario.LaptopId], s.ParticipantIds));
        Assert.Equal(call.ToolCallId, steps[0].ToolCallId);
    }

    private static async Task<TEvent> SingleAsync<TEvent>(GroupsModuleHost host) where TEvent : class, IIntegrationEvent
    {
        await host.WaitForEmptyQueuesAsync();
        return Assert.Single(host.Published.Of<TEvent>());
    }

    private static void AssertFor(IEnumerable<Guid> expected, IEnumerable<Guid> actual) => Assert.Equal(expected.Order(), actual.Order());
}

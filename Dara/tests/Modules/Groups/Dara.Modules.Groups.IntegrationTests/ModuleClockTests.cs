using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.EndPlanStep;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.CancelToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.RequestMemberToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.TimeOutToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Groups.IntegrationTests;

// every time the module keeps or compares is the one of its clock, which only the test moves; the loops of the module do not run, so
// the test sends their commands itself
public class ModuleClockTests
{
    private readonly FakeTimeProvider _clock = new(Now);

    private static DateTime Minute(int minute) => Now.AddMinutes(minute);

    private void MoveTo(int minute) => _clock.SetUtcNow(Minute(minute));

    private async Task<(GroupsModuleHost Host, PlanningScenario Scenario)> StartAsync(params ScriptedRound[] rounds)
    {
        // the time limit of the model is on the same clock, so it is longer than any wait of a test
        var settings = new GroupsHostSettings(ModelTimeoutSeconds: 600, ModuleClock: _clock);
        var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, settings, rounds);
        return (host, await PlanningScenario.CreateAsync(host));
    }

    // a run with a plan of one call for the phone, planned at once
    private static async Task<AgentRunDto> PlanAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await scenario.StartRunAsync(host);
        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId, scenario.BobId));
        return await PlanningScenario.GetRunAsync(host, runId);
    }

    private static async Task<ToolCallDto> RequestAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var run = await PlanAsync(host, scenario);
        await host.ExecuteAsync(new ApproveExecutionPlanCommand(run.AgentRunId, scenario.PhoneId));
        await host.ExecuteAsync(new RequestMemberToolCallCommand(run.AgentRunId, run.Steps[0].ToolCallId));
        return await GetCallAsync(host, run.Steps[0].ToolCallId);
    }

    private static async Task<ToolCallDto> GetCallAsync(GroupsModuleHost host, Guid toolCallId) =>
        (await host.QueryAsync<GetToolCallQuery, ToolCallDto?>(new GetToolCallQuery(toolCallId)))!;

    private static Task<Group> ReadGroupAsync(GroupsModuleHost host, Guid groupId) =>
        host.ReadAsync(read => read.Query<Group>().SingleAsync(g => g.Id == new GroupId(groupId), TestContext.Current.CancellationToken));

    [Fact]
    public async Task CodeOfTheGroupStopsWorkingAtTheGivenMoment()
    {
        var (host, scenario) = await StartAsync();
        await using var _ = host;
        await AssertBrokenAsync<JoinCodeMustExpireInFutureRule>(() =>
            host.ExecuteAsync<RegenerateJoinCodeCommand, RegenerateJoinCodeResult>(new RegenerateJoinCodeCommand(scenario.GroupId, scenario.PhoneId, Now)));
        var code = await host.ExecuteAsync<RegenerateJoinCodeCommand, RegenerateJoinCodeResult>(new RegenerateJoinCodeCommand(scenario.GroupId, scenario.PhoneId, Minute(10)));
        var lastOne = Guid.NewGuid();
        await host.ExecuteAsync(new CreateMemberCommand(lastOne, scenario.EveId, "PluginHost", "Eve-Pc"));

        _clock.SetUtcNow(Minute(10).AddTicks(-1));
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.StrangerId, code.JoinCode));
        MoveTo(10);
        await AssertBrokenAsync<ProvidedGroupJoiningCodeMustBeValidRule>(() =>
            host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, lastOne, code.JoinCode)));

        Assert.Equal([scenario.PhoneId, scenario.LaptopId, scenario.StrangerId], (await ReadGroupAsync(host, scenario.GroupId)).MemberIds.Select(id => id.Value));
    }

    [Fact]
    public async Task MessagesKeepTheMomentTheyWereSentAndTracesTheOneOfTheirEvent()
    {
        var (host, scenario) = await StartAsync();
        await using var _ = host;

        MoveTo(2);
        await scenario.SendAsync(host, scenario.PhoneId, MessageChannel.Chat, "hello");
        MoveTo(3);
        await host.ExecuteAsync(new RecordGroupMessageCommand(Guid.NewGuid(), scenario.GroupId, MessageChannel.Chat, new ServerAuthor(),
            new MemberJoined(new MemberId(scenario.LaptopId)), Minute(1)));

        Assert.Equal([Minute(2), Minute(1)], (await scenario.GetMessagesAsync(host)).Items.Select(m => m.SentAt));
    }

    [Fact]
    public async Task GroupKeepsWhenItBeganAndEnded()
    {
        var (host, scenario) = await StartAsync();
        await using var _ = host;
        MoveTo(1);
        var garage = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.StrangerId, "Garage"));

        MoveTo(2);
        await host.ExecuteAsync(new LeaveGroupCommand(garage.GroupId, scenario.StrangerId));
        MoveTo(3);
        await host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId));

        var left = await ReadGroupAsync(host, garage.GroupId);
        var deleted = await ReadGroupAsync(host, scenario.GroupId);
        Assert.Equal((Minute(1), Minute(2)), (left.CreatedAt, left.DeletedAt!.Value));
        Assert.Equal((Now, Minute(3)), (deleted.CreatedAt, deleted.DeletedAt!.Value));
    }

    // the model may think for minutes, the plan is as old as its answer
    [Fact]
    public async Task EveryStageOfARunIsTakenFromTheClock()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (host, scenario) = await StartAsync(WaitsFor(gate.Task, Calls((PlanningScenario.GetFolderAlias, "{}"))));
        await using var _ = host;

        MoveTo(1);
        var runId = await scenario.StartRunAsync(host);
        MoveTo(2);
        var planning = host.ExecuteAsync(new GenerateExecutionPlanCommand(runId, scenario.BobId));
        await Eventually.WaitUntilAsync(() => Task.FromResult(host.Model.Client.Requests.Count == 1), "the question to the model");
        MoveTo(3);
        gate.SetResult();
        await planning;
        MoveTo(4);
        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));
        MoveTo(5);
        var callId = (await PlanningScenario.GetRunAsync(host, runId)).Steps[0].ToolCallId;
        await host.ExecuteAsync(new RequestMemberToolCallCommand(runId, callId));
        MoveTo(6);
        await host.ExecuteAsync(new ReportToolCallResultCommand(callId, scenario.PhoneId, true, "\"/photos\"", null));
        MoveTo(7);
        await host.ExecuteAsync(new EndPlanStepCommand(runId, callId, MemberToolCallStatus.Completed, null));

        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        var call = await GetCallAsync(host, callId);
        Assert.Equal((Minute(1), Minute(3), Minute(4), Minute(7)), (run.StartedAt, run.PlanCreatedAt!.Value, run.DecidedAt!.Value, run.EndedAt!.Value));
        Assert.Equal((Minute(5), Minute(6)), (call.CreatedAt, call.EndedAt!.Value));
    }

    [Fact]
    public async Task RunStoppedByAMemberOrTheServerEndsAtThatMoment()
    {
        var (host, scenario) = await StartAsync(Calls((PlanningScenario.GetFolderAlias, "{}")), Text("done"));
        await using var _ = host;
        var rejected = (await PlanAsync(host, scenario)).AgentRunId;
        var cancelled = await scenario.StartRunAsync(host, authorId: scenario.LaptopId);

        MoveTo(1);
        await host.ExecuteAsync(new RejectExecutionPlanCommand(rejected, scenario.PhoneId));
        MoveTo(2);
        await host.ExecuteAsync(new CancelAgentRunCommand(cancelled, scenario.LaptopId));
        MoveTo(3);
        var aborted = await scenario.StartRunAsync(host);
        MoveTo(4);
        await host.ExecuteAsync(new AbortAgentRunCommand(aborted, "the group was deleted"));

        Assert.Equal(Minute(1), (await PlanningScenario.GetRunAsync(host, rejected)).EndedAt);
        Assert.Equal(Minute(2), (await PlanningScenario.GetRunAsync(host, cancelled)).EndedAt);
        Assert.Equal(Minute(4), (await PlanningScenario.GetRunAsync(host, aborted)).EndedAt);
    }

    [Fact]
    public async Task CallThatDoesNotSucceedEndsAtThatMoment()
    {
        var plan = Calls((PlanningScenario.GetFolderAlias, "{}"));
        var (host, scenario) = await StartAsync(plan, Text("done"), plan, Text("done"), plan, Text("done"));
        await using var _ = host;

        var rejected = (await RequestAsync(host, scenario)).ToolCallId;
        MoveTo(1);
        await host.ExecuteAsync(new RejectToolCallCommand(rejected, scenario.PhoneId, "switched off"));
        await EndRunAsync(rejected);

        var cancelled = (await RequestAsync(host, scenario)).ToolCallId;
        MoveTo(2);
        await host.ExecuteAsync(new CancelToolCallCommand(cancelled));
        await EndRunAsync(cancelled);

        var timedOut = (await RequestAsync(host, scenario)).ToolCallId;
        MoveTo(3);
        await host.ExecuteAsync(new TimeOutToolCallCommand(timedOut));

        Assert.Equal(("Rejected", Minute(1)), await GetEndAsync(rejected));
        Assert.Equal(("Cancelled", Minute(2)), await GetEndAsync(cancelled));
        Assert.Equal(("TimedOut", Minute(3)), await GetEndAsync(timedOut));

        async Task EndRunAsync(Guid toolCallId)
        {
            var call = await GetCallAsync(host, toolCallId);
            await host.ExecuteAsync(new EndPlanStepCommand(call.AgentRunId, toolCallId, MemberToolCallStatus.Rejected, "stopped"));
        }

        async Task<(string, DateTime)> GetEndAsync(Guid toolCallId)
        {
            var call = await GetCallAsync(host, toolCallId);
            return (call.Status, call.EndedAt!.Value);
        }
    }
}

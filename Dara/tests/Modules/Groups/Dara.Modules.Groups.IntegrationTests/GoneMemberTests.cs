using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.RequestMemberToolCall;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Modules.Identity.Integration.Clients;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// a device that is not in the group any more does nothing for it: a run that still needs the device ends and names it, a run that
// has everything from it goes on
public class GoneMemberTests
{
    private const string LaptopIsGone = "Bob-Laptop no longer takes part in the group";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlanThatWaitsForADecisionEndsWithTheDeviceOfItsStep(bool removed)
    {
        await using var run = await PlannedRun.CreateAsync();

        await RemoveLaptopAsync(run.Host, run.Scenario, removed);

        await AssertEndedAsync(run, "step 1 (Camera.TakePhoto) cannot run: " + LaptopIsGone, ["Cancelled", "Cancelled", "Cancelled"]);
        Assert.Empty(run.Host.Published.Of<ToolCallAssignedIntegrationEvent>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StepAlreadyOnTheDeviceIsCancelledAndItsLateResultRefused(bool removed)
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await RemoveLaptopAsync(run.Host, run.Scenario, removed);

        await run.AssertStoppedAsync(call);
        Assert.Contains(LaptopIsGone, (await run.GetAsync()).FailureReason);
    }

    // the call is taken back a moment later, until then a device that connects again finds nothing to run
    [Theory]
    [InlineData("removed")]
    [InlineData("left")]
    [InlineData("group deleted")]
    public async Task CallNotYetTakenBackIsNeitherGivenToTheDeviceNorAnswered(string reason)
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");
        await run.Host.WaitForEmptyQueuesAsync();
        await run.Host.StopWorkersAsync();

        await (reason == "group deleted"
            ? run.Host.ExecuteAsync(new DeleteGroupCommand(run.Scenario.GroupId, run.Scenario.PhoneId))
            : RemoveLaptopAsync(run.Host, run.Scenario, removed: reason == "removed"));

        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
        await AssertBrokenAsync<ExecutorMustBeInGroupRule>(() =>
            run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.LaptopId, true, "\"photo-bytes\"", null)));
        await AssertBrokenAsync<ExecutorMustBeInGroupRule>(() =>
            run.Host.ExecuteAsync(new RejectToolCallCommand(call.ToolCallId, run.LaptopId, "no camera")));
        Assert.Equal("Waiting", (await run.GetCallAsync(call.ToolCallId)).Status);
    }

    // back in the group before its call was taken back: the run goes on, so the device has to get the call again
    [Fact]
    public async Task DeviceThatIsBackInTheGroupFinishesItsCall()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");
        await run.Host.WaitForEmptyQueuesAsync();
        await run.Host.StopWorkersAsync();

        await RemoveLaptopAsync(run.Host, run.Scenario, removed: true);
        await run.Scenario.JoinAsync(run.Host, run.LaptopId);

        var call = Assert.Single(await run.GetInboxAsync(run.LaptopId));
        await run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.LaptopId, true, "\"photo-bytes\"", null));
        Assert.Equal("Completed", (await run.GetCallAsync(call.ToolCallId)).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaterStepNeverReachesTheDevice(bool removed)
    {
        await using var run = await PlannedRun.CreateAsync(plan: [Calls((PlanningScenario.GetFolderAlias, "{}"), (PlanningScenario.TakePhotoAlias, "{}"))]);
        await run.ApproveAsync();
        await run.WaitForCallAsync(run.PhoneId, "Photos.GetFolder");

        await RemoveLaptopAsync(run.Host, run.Scenario, removed);

        await AssertEndedAsync(run, "step 2 (Camera.TakePhoto) cannot run: " + LaptopIsGone, ["Cancelled", "Cancelled"]);
        Assert.Equal(run.PhoneId, Assert.Single(run.Host.Published.Of<ToolCallAssignedIntegrationEvent>()).MemberId);
    }

    // the step may be ready before anything else learns that the member is gone
    [Fact]
    public async Task ReadyStepIsNotRequestedFromADeviceThatIsGone()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.Host.StopWorkersAsync();
        await run.ApproveAsync();
        await RemoveLaptopAsync(run.Host, run.Scenario, removed: true);

        await run.Host.ExecuteAsync(new RequestMemberToolCallCommand(run.Id, (await run.GetAsync()).Steps[0].ToolCallId));

        var ended = await run.GetAsync();
        Assert.Equal("Cancelled", ended.Status);
        Assert.Contains(LaptopIsGone, ended.FailureReason);
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
    }

    [Fact]
    public async Task RunThatNeedsNothingMoreFromTheDeviceGoesOn()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"photo-bytes\"");
        await run.WaitForCallAsync(run.PhoneId, "Photos.GetFolder");

        await RemoveLaptopAsync(run.Host, run.Scenario, removed: true);
        await run.Host.WaitForEmptyQueuesAsync();
        await run.AnswerAsync(run.PhoneId, "Photos.GetFolder", "\"/photos\"");
        await run.AnswerAsync(run.PhoneId, "FileTools.SaveFile", "true");

        Assert.Equal("Completed", (await run.WaitForEndAsync()).Status);
    }

    [Fact]
    public async Task PlanMadeAfterTheDeviceWasRemovedEndsWithoutADecision()
    {
        var model = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 60),
            WaitsFor(model.Task, Calls((PlanningScenario.TakePhotoAlias, "{}"))));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);

        await RemoveLaptopAsync(host, scenario, removed: true);
        model.SetResult();

        var ended = await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "the end of the run");
        Assert.Equal("Cancelled", ended.Status);
        Assert.Contains(LaptopIsGone, ended.FailureReason);
    }

    // nobody else may decide about the plan, so without its author the run would wait for ever
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunEndsWithItsAuthor(bool removed)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Calls((PlanningScenario.GetFolderAlias, "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, authorId: scenario.LaptopId);

        await RemoveLaptopAsync(host, scenario, removed);

        var ended = await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "the end of the run");
        Assert.Equal(("Cancelled", "the author Bob-Laptop no longer takes part in the group"), (ended.Status, ended.FailureReason));
    }

    // it stays in the group as history, but nobody can decide or answer on it any more
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RevokedDeviceEndsTheRunsThatNeedIt(bool author)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Calls((author ? PlanningScenario.GetFolderAlias : PlanningScenario.TakePhotoAlias, "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.PlanAsync(host, authorId: author ? scenario.LaptopId : scenario.PhoneId);

        await host.EventBus.PublishAsync(new ClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.LaptopId, scenario.BobId, "PluginHost", scenario.PhoneId));

        var ended = await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "the end of the run");
        Assert.Equal(("Cancelled", author ? "the author " + LaptopIsGone : "step 1 (Camera.TakePhoto) cannot run: " + LaptopIsGone), (ended.Status, ended.FailureReason));
    }

    private static Task RemoveLaptopAsync(GroupsModuleHost host, PlanningScenario scenario, bool removed) => removed
        ? host.ExecuteAsync(new RemoveMemberCommand(scenario.GroupId, scenario.PhoneId, scenario.LaptopId))
        : host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId));

    // the author, the clients and the chat learn the same reason
    private static async Task AssertEndedAsync(PlannedRun run, string reason, string[] stepStatuses)
    {
        var ended = await run.WaitForEndAsync();
        Assert.Equal(("Cancelled", reason), (ended.Status, ended.FailureReason));
        await run.Host.WaitForEmptyQueuesAsync();
        Assert.Equal(stepStatuses, await run.GetStepStatusesAsync());
        Assert.Single((await run.Scenario.GetMessagesAsync(run.Host, MessageChannel.Agent)).Items, m => m.Content.Kind == "RunEnded");
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
    }
}

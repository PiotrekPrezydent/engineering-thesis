using System.Text.Json;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// approved plan -> a call for the device of each step -> its result -> the next step -> the answer; and every other way a run
// ends while its devices work. The devices are played by the tests through the same commands and queries the host uses
public class PlanExecutionTests
{
    [Fact]
    public async Task DeviceOfTheFirstStepGetsItsCallRightAfterTheApproval()
    {
        await using var run = await PlannedRun.CreateAsync();
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));

        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        Assert.Equal((run.Id, run.Scenario.LaptopInstallationId), (call.AgentRunId, call.InstallationId));
        Assert.Equal(90, Argument(call, "quality").GetInt32());
        // the next step waits for the result of this one
        Assert.Empty(await run.GetInboxAsync(run.PhoneId));
        Assert.Equal(["Requested", "Pending", "Pending"], await run.GetStepStatusesAsync());
    }

    [Fact]
    public async Task ResultsGoToTheNextStepsAndTheLastOneGivesTheAuthorTheAnswer()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();

        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"photo-bytes\"");
        await run.AnswerAsync(run.PhoneId, "Photos.GetFolder", "\"/photos\"");
        var save = await run.AnswerAsync(run.PhoneId, "FileTools.SaveFile", "true");

        Assert.Equal("/photos/photo.jpg", Argument(save, "path").GetString());
        Assert.Equal("photo-bytes", Argument(save, "content").GetString());
        var ended = await run.WaitForEndAsync();
        Assert.Equal(("Completed", null, run.PhoneId), (ended.Status, ended.FailureReason, ended.AuthorId));
        var completed = await run.GetAsync();
        Assert.Equal("The photo is in /photos.", completed.Answer);
        Assert.Equal([("Completed", "\"photo-bytes\""), ("Completed", "\"/photos\""), ("Completed", "true")],
            completed.Steps.Select(s => (s.Status, s.ResultJson)));
    }

    [Fact]
    public async Task AnswerTooLongWithTheResultsInItSaysWhereTheyAre()
    {
        await using var run = await PlannedRun.CreateAsync(plan: [Calls((PlanningScenario.TakePhotoAlias, "{}")), Text("{{result:1}}{{result:1}}")]);
        await run.ApproveAsync();

        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", $"\"{new string('a', 200_000)}\"");

        Assert.Equal("Completed", (await run.WaitForEndAsync()).Status);
        Assert.Equal("The step of the plan completed. The answer is too long to show, the results are in the steps.", (await run.GetAsync()).Answer);
    }

    [Fact]
    public async Task StepRejectedByItsDeviceEndsTheRunWithTheReasonOfTheDevice()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"photo-bytes\"");
        var call = await run.WaitForCallAsync(run.PhoneId, "Photos.GetFolder");

        await run.Host.ExecuteAsync(new RejectToolCallCommand(call.ToolCallId, run.PhoneId, "photos are turned off"));

        await run.AssertFailedAsync("photos are turned off", ["Completed", "Failed", "Cancelled"]);
        Assert.Equal("Rejected", (await run.GetCallAsync(call.ToolCallId)).Status);
    }

    [Fact]
    public async Task StepThatFailedOnItsDeviceEndsTheRunWithTheErrorOfTheDevice()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.LaptopId, false, null, "the camera is busy"));

        await run.AssertFailedAsync("the camera is busy", ["Failed", "Cancelled", "Cancelled"]);
        Assert.Equal("Failed", (await run.GetCallAsync(call.ToolCallId)).Status);
    }

    [Fact]
    public async Task ResultOfAnotherTypeThanTheMethodReturnsFailsTheRunAndIsNotKept()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();

        var call = await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "123");

        await run.AssertFailedAsync(null, ["Failed", "Cancelled", "Cancelled"]);
        var failed = await run.GetCallAsync(call.ToolCallId);
        Assert.Equal(("Failed", null), (failed.Status, failed.ResultJson));
    }

    [Fact]
    public async Task ResultThatDoesNotFitTheNextStepFailsTheRunBeforeItsDeviceIsAsked()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"photo-bytes\"");

        // the path of the save has to start with a slash
        await run.AnswerAsync(run.PhoneId, "Photos.GetFolder", "\"photos\"");

        await run.AssertFailedAsync(null, ["Completed", "Completed", "Failed"]);
        Assert.Equal(2, run.Host.Published.Of<ToolCallAssignedIntegrationEvent>().Count());
    }

    [Fact]
    public async Task OnlyTheDeviceOfTheStepAnswersAndOnlyOnce()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await AssertBrokenAsync<OnlyExecutorCanAnswerToolCallRule>(() =>
            run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.PhoneId, true, "\"other\"", null)));
        await AssertBrokenAsync<OnlyExecutorCanAnswerToolCallRule>(() =>
            run.Host.ExecuteAsync(new RejectToolCallCommand(call.ToolCallId, run.PhoneId, "no")));
        Assert.Equal("Waiting", (await run.GetCallAsync(call.ToolCallId)).Status);

        await run.AnswerAsync(run.LaptopId, "Camera.TakePhoto", "\"first\"");
        await AssertBrokenAsync<ToolCallMustBeWaitingRule>(() =>
            run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.LaptopId, true, "\"second\"", null)));
        Assert.Equal("\"first\"", (await run.GetCallAsync(call.ToolCallId)).ResultJson);
    }

    [Fact]
    public async Task DeviceThatDoesNotAnswerWithinFiveMinutesFailsTheRunAndItsLateResultChangesNothing()
    {
        var clock = new WorkerClock(new ToolCallTimeoutOptions().CheckInterval);
        await using var run = await PlannedRun.CreateAsync(clock);
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await clock.AdvancePastCheckAsync(TimeSpan.FromMinutes(4.5));
        Assert.Equal("Waiting", (await run.GetCallAsync(call.ToolCallId)).Status);
        Assert.Equal("Executing", (await run.GetAsync()).Status);

        await clock.AdvancePastCheckAsync(TimeSpan.FromMinutes(1));
        await run.AssertFailedAsync("did not answer in time", ["Failed", "Cancelled", "Cancelled"]);
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
        // the device hears that nobody waits for its method any more
        await run.Host.Published.WaitForAsync<ToolCallWithdrawnIntegrationEvent>(e => e.ToolCallId == call.ToolCallId && e.MemberId == run.LaptopId,
            "the withdrawal of the call");

        await AssertBrokenAsync<ToolCallMustBeWaitingRule>(() =>
            run.Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, run.LaptopId, true, "\"late\"", null)));
        var timedOut = await run.GetCallAsync(call.ToolCallId);
        Assert.Equal(("TimedOut", null), (timedOut.Status, timedOut.ResultJson));
        Assert.Equal("Failed", (await run.GetAsync()).Status);
    }

    [Fact]
    public async Task CancelWhileADeviceWorksTakesTheCallBackAndEndsTheRun()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await run.Host.ExecuteAsync(new CancelAgentRunCommand(run.Id, run.PhoneId));

        await run.AssertStoppedAsync(call);
    }

    [Fact]
    public async Task DeletedGroupStopsItsRunAndTakesTheCallBack()
    {
        await using var run = await PlannedRun.CreateAsync();
        await run.ApproveAsync();
        var call = await run.WaitForCallAsync(run.LaptopId, "Camera.TakePhoto");

        await run.Host.ExecuteAsync(new DeleteGroupCommand(run.Scenario.GroupId, run.Scenario.PhoneId));

        await run.AssertStoppedAsync(call);
        // nobody of the group stopped it, so the run says why it ended
        Assert.False(string.IsNullOrWhiteSpace((await run.GetAsync()).FailureReason));
    }

    [Fact]
    public async Task RejectedPlanCancelsItsStepsAndReachesNoDevice()
    {
        await using var run = await PlannedRun.CreateAsync();

        await run.Host.ExecuteAsync(new RejectExecutionPlanCommand(run.Id, run.PhoneId));

        await run.Host.Published.WaitForAsync<AgentRunStatusChangedIntegrationEvent>(
            e => e.AgentRunId == run.Id && e.Status == "Rejected", "the rejection for the author");
        await run.Host.WaitForEmptyQueuesAsync();
        Assert.Equal(["Cancelled", "Cancelled", "Cancelled"], await run.GetStepStatusesAsync());
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
        Assert.Empty(run.Host.Published.Of<ToolCallAssignedIntegrationEvent>());
    }

    private static JsonElement Argument(AssignedToolCallDto call, string name)
    {
        using var arguments = JsonDocument.Parse(call.ArgumentsJson);
        return arguments.RootElement.GetProperty(name).Clone();
    }
}

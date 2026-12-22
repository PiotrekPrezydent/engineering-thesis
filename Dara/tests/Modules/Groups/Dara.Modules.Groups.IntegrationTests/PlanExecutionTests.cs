using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// approved plan -> a call for the device of each step -> its result -> the next step -> the answer; and every other way a run
// ends while its devices work. The devices are played by the tests through the same commands and queries the host uses
public class PlanExecutionTests
{
    // photo of the laptop (1), folder of the phone (2), both used by the save on the phone (3)
    private static ScriptedRound[] PhotoPlan =>
    [
        Calls((GenerateExecutionPlanTests.TakePhotoAlias, """{"quality":90}"""), (GenerateExecutionPlanTests.GetFolderAlias, "{}")),
        Calls((GenerateExecutionPlanTests.SaveFileAlias, """{"path":"{{result:2}}/photo.jpg","content":"{{result:1}}"}""")),
        Text("The photo is in {{result:2}}.")
    ];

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
        Assert.Equal(2, run.Host.Published.OfType<ToolCallAssignedIntegrationEvent>().Count());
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

        await run.Host.ExecuteAsync(new DeleteGroupCommand(run.Scenario.GroupId, run.PhoneId));

        await run.AssertStoppedAsync(call);
        // nobody of the group stopped it, so the run says why it ended
        Assert.False(string.IsNullOrWhiteSpace((await run.GetAsync()).FailureReason));
    }

    [Fact]
    public async Task RejectedPlanCancelsItsStepsAndReachesNoDevice()
    {
        await using var run = await PlannedRun.CreateAsync();

        await run.Host.ExecuteAsync(new RejectExecutionPlanCommand(run.Id, run.PhoneId));

        await run.Host.WaitForPublishedAsync<AgentRunStatusChangedIntegrationEvent>(
            e => e.AgentRunId == run.Id && e.Status == "Rejected", "the rejection for the author");
        await run.WaitForEmptyQueuesAsync();
        Assert.Equal(["Cancelled", "Cancelled", "Cancelled"], await run.GetStepStatusesAsync());
        Assert.Empty(await run.GetInboxAsync(run.LaptopId));
        Assert.Empty(run.Host.Published.OfType<ToolCallAssignedIntegrationEvent>());
    }

    private static JsonElement Argument(AssignedToolCallDto call, string name)
    {
        using var arguments = JsonDocument.Parse(call.ArgumentsJson);
        return arguments.RootElement.GetProperty(name).Clone();
    }

    // the module with a run whose photo plan waits for the decision of its author, the phone
    private sealed class PlannedRun : IAsyncDisposable
    {
        public required GroupsModuleHost Host { get; init; }
        public required PlanningScenario Scenario { get; init; }
        public required Guid Id { get; init; }

        public Guid PhoneId => Scenario.PhoneId;
        public Guid LaptopId => Scenario.LaptopId;

        public static async Task<PlannedRun> CreateAsync(TimeProvider? timeoutClock = null)
        {
            var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, timeoutClock, PhotoPlan);
            var scenario = await PlanningScenario.CreateAsync(host);
            var runId = await GenerateExecutionPlanTests.StartAsync(host, scenario);
            await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "the plan");
            return new PlannedRun { Host = host, Scenario = scenario, Id = runId };
        }

        public Task ApproveAsync() => Host.ExecuteAsync(new ApproveExecutionPlanCommand(Id, PhoneId));

        public async Task<AgentRunDto> GetAsync() => (await Host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(Id)))!;

        public async Task<List<string>> GetStepStatusesAsync() => (await GetAsync()).Steps.Select(s => s.Status).ToList();

        public async Task<ToolCallDto> GetCallAsync(Guid toolCallId) =>
            (await Host.QueryAsync<GetToolCallQuery, ToolCallDto?>(new GetToolCallQuery(toolCallId)))!;

        public Task<List<AssignedToolCallDto>> GetInboxAsync(Guid deviceId) =>
            Host.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(deviceId));

        // a device learns about its call from the event and then reads its inbox
        public async Task<AssignedToolCallDto> WaitForCallAsync(Guid deviceId, string methodKey)
        {
            var call = await Eventually.WaitForAsync(async () =>
                (await GetInboxAsync(deviceId)).SingleOrDefault(c => c.MethodKey == methodKey), $"the call of {methodKey}");
            await Host.WaitForPublishedAsync<ToolCallAssignedIntegrationEvent>(
                e => e.ToolCallId == call.ToolCallId && e.MemberId == deviceId && e.AgentRunId == Id, $"the event with the call of {methodKey}");
            return call;
        }

        public async Task<AssignedToolCallDto> AnswerAsync(Guid deviceId, string methodKey, string resultJson)
        {
            var call = await WaitForCallAsync(deviceId, methodKey);
            await Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, deviceId, true, resultJson, null));
            return call;
        }

        public Task<AgentRunEndedIntegrationEvent> WaitForEndAsync() =>
            Host.WaitForPublishedAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == Id, "the end of the run");

        // a message is processed together with what it queues, so with empty queues nothing more can happen on its own
        public Task WaitForEmptyQueuesAsync() => Eventually.WaitUntilAsync(async () =>
            (await Host.Root.ReadQueuesAsync(TestContext.Current.CancellationToken)).Pending == 0, "empty queues of the module");

        // the author learns the reason, there is no answer and no device has anything left to do
        public async Task AssertFailedAsync(string? reason, string[] stepStatuses)
        {
            var ended = await WaitForEndAsync();
            await WaitForEmptyQueuesAsync();
            Assert.Equal(("Failed", PhoneId), (ended.Status, ended.AuthorId));
            Assert.False(string.IsNullOrWhiteSpace(ended.FailureReason));
            if (reason is not null)
                Assert.Contains(reason, ended.FailureReason);

            var run = await GetAsync();
            Assert.Equal(("Failed", ended.FailureReason, null), (run.Status, run.FailureReason, run.Answer));
            Assert.Equal(stepStatuses, run.Steps.Select(s => s.Status));
            Assert.Empty(await GetInboxAsync(LaptopId));
            Assert.Empty(await GetInboxAsync(PhoneId));
        }

        // the first step was in progress; the device that works on it cannot answer any more
        public async Task AssertStoppedAsync(AssignedToolCallDto call)
        {
            Assert.Equal("Cancelled", (await WaitForEndAsync()).Status);
            await Eventually.WaitUntilAsync(async () => (await GetStepStatusesAsync()).All(s => s == "Cancelled"), "every step cancelled");
            Assert.Empty(await GetInboxAsync(LaptopId));

            await AssertBrokenAsync<ToolCallMustBeWaitingRule>(() =>
                Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, LaptopId, true, "\"late\"", null)));
            Assert.Equal("Cancelled", (await GetCallAsync(call.ToolCallId)).Status);
            await WaitForEmptyQueuesAsync();
            Assert.Equal("Cancelled", (await GetAsync()).Status);
            Assert.Single(Host.Published.OfType<ToolCallAssignedIntegrationEvent>());
        }

        public ValueTask DisposeAsync() => Host.DisposeAsync();
    }
}

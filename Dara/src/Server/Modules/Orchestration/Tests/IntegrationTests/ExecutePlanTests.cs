using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Identity.Integration;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.ApproveExecutionPlan;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.CancelAgentRun;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAgentRun;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.ReportPlanStepResult;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Server.Modules.Orchestration.Integration;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

// an approved plan: every step saved as sent, delivered to a stub client, answered by an http result, one by one
public class ExecutePlanTests
{
    private static async Task<(OrchestrationModuleHost Host, PlanningScenario Scenario, Guid RunId)> ApprovedPhotoRunAsync()
    {
        var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, GenerateExecutionPlanTests.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await GenerateExecutionPlanTests.StartAsync(host, scenario);
        await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");
        await host.ExecuteAsync(new ApproveExecutionPlanCommand(runId, scenario.PhoneId));
        return (host, scenario, runId);
    }

    private static Task<PlanStepStatusChangedIntegrationEvent> WaitForStepAsync(OrchestrationModuleHost host, Guid runId, int number,
        string status)
    {
        return host.WaitForPublishedAsync<PlanStepStatusChangedIntegrationEvent>(
            e => e.AgentRunId == runId && e.Number == number && e.Status == status, $"step {number} {status}");
    }

    private static Task<AgentRunEndedIntegrationEvent> WaitForEndAsync(OrchestrationModuleHost host, Guid runId)
    {
        return host.WaitForPublishedAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "end of the run");
    }

    private static async Task<AgentRunDto> RunAsync(OrchestrationModuleHost host, PlanningScenario scenario, Guid runId)
    {
        return (await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId, scenario.PhoneId)))!;
    }

    private static string Argument(PlanStepDelivery delivery, string name) => delivery.Arguments.Single(a => a.Name == name).Json;

    [Fact]
    public async Task StepsRunOneByOneWithValuesFromEarlierResults()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;

        var photo = await host.Dispatcher.WaitForDeliveryAsync(1);
        Assert.Equal((runId, scenario.LaptopId, scenario.TakePhotoId, "Camera.TakePhoto"),
            (photo.AgentRunId, photo.ClientId, photo.FunctionId, photo.FunctionName));
        Assert.Equal("90", Argument(photo, "quality"));
        await WaitForStepAsync(host, runId, 1, "Running");
        await host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.LaptopId, "\"base64-photo\""));

        var folder = await host.Dispatcher.WaitForDeliveryAsync(2);
        Assert.Equal((scenario.PhoneId, "Photos.GetFolder"), (folder.ClientId, folder.FunctionName));
        Assert.Empty(folder.Arguments);
        await host.ExecuteAsync(new CompletePlanStepCommand(folder.StepId, scenario.PhoneId, "\"/photos\""));

        var save = await host.Dispatcher.WaitForDeliveryAsync(3);
        Assert.Equal("\"/photos/photo.jpg\"", Argument(save, "path"));
        Assert.Equal("\"base64-photo\"", Argument(save, "content"));
        await host.ExecuteAsync(new CompletePlanStepCommand(save.StepId, scenario.PhoneId, "true"));

        var ended = await WaitForEndAsync(host, runId);
        Assert.Equal(("Completed", null), (ended.Status, ended.FailureReason));

        var run = await RunAsync(host, scenario, runId);
        Assert.Equal("Completed", run.Status);
        Assert.Equal(["\"base64-photo\"", "\"/photos\"", "true"], run.Steps.Select(s => s.ResultJson));
        Assert.All(run.Steps, s => Assert.Equal("Completed", s.Status));
        Assert.Equal("""{"path":"/photos/photo.jpg","content":"base64-photo"}""", run.Steps[2].SentArgumentsJson);
        Assert.Equal(3, host.Dispatcher.Deliveries.Count);
    }

    [Fact]
    public async Task RejectedStepStopsThePlanAndTheRestIsCancelled()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        host.Dispatcher.Respond = _ => Task.FromResult<PlanStepDeliveryResult>(new PlanStepRejected("plugins are not loaded yet"));

        var ended = await WaitForEndAsync(host, runId);

        Assert.Equal("Failed", ended.Status);
        Assert.Equal("step 1 (Camera.TakePhoto) Failed: the client rejected the step: plugins are not loaded yet", ended.FailureReason);
        Assert.Equal(["Failed", "Cancelled", "Cancelled"], (await RunAsync(host, scenario, runId)).Steps.Select(s => s.Status));
        Assert.Single(host.Dispatcher.Deliveries);
    }

    [Fact]
    public async Task ResultOfAWrongTypeFailsTheStep()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        var photo = await host.Dispatcher.WaitForDeliveryAsync(1);
        await WaitForStepAsync(host, runId, 1, "Running");

        await host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.LaptopId, "5"));

        var ended = await WaitForEndAsync(host, runId);
        Assert.Equal("step 1 (Camera.TakePhoto) Failed: the result does not fit the return type: result must be a string", ended.FailureReason);
    }

    [Fact]
    public async Task ClientErrorStopsThePlan()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        var photo = await host.Dispatcher.WaitForDeliveryAsync(1);
        await WaitForStepAsync(host, runId, 1, "Running");

        await host.ExecuteAsync(new FailPlanStepCommand(photo.StepId, scenario.LaptopId, "the camera is busy"));

        var ended = await WaitForEndAsync(host, runId);
        Assert.Equal("step 1 (Camera.TakePhoto) Failed: the camera is busy", ended.FailureReason);
    }

    [Fact]
    public async Task ResultBeforeTheAckEndsTheStepAndThePlanGoesOn()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        host.Dispatcher.Respond = async delivery =>
        {
            // the function was quick and its result came over http before the ack
            if (delivery.FunctionName == "Camera.TakePhoto")
                await host.ExecuteAsync(new CompletePlanStepCommand(delivery.StepId, delivery.ClientId, "\"quick\""));

            return new PlanStepAccepted();
        };

        var folder = await host.Dispatcher.WaitForDeliveryAsync(2);

        Assert.Equal("Photos.GetFolder", folder.FunctionName);
        var run = await RunAsync(host, scenario, runId);
        Assert.Equal(("Completed", "\"quick\""), (run.Steps[0].Status, run.Steps[0].ResultJson));
    }

    [Fact]
    public async Task StepWithoutAnAckTimesOutAndStopsThePlan()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        host.Dispatcher.Respond = _ => Task.FromResult<PlanStepDeliveryResult>(new PlanStepNotDelivered("no ack within 10 s"));

        var ended = await WaitForEndAsync(host, runId);

        Assert.Equal("Failed", ended.Status);
        Assert.Equal(["TimedOut", "Cancelled", "Cancelled"], (await RunAsync(host, scenario, runId)).Steps.Select(s => s.Status));
    }

    [Fact]
    public async Task DisconnectOfTheClientTimesOutItsStepInProgress()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        await host.Dispatcher.WaitForDeliveryAsync(1);
        await WaitForStepAsync(host, runId, 1, "Running");

        await host.EventBus.PublishAsync(new ClientDisconnectedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenario.LaptopId, Guid.NewGuid(), 7));

        var ended = await WaitForEndAsync(host, runId);
        Assert.Equal("Failed", ended.Status);
        Assert.StartsWith("step 1 (Camera.TakePhoto) TimedOut", ended.FailureReason);
    }

    [Fact]
    public async Task AuthorCancelsAndTheLateResultOfTheStepInProgressIsRecorded()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        var photo = await host.Dispatcher.WaitForDeliveryAsync(1);
        await WaitForStepAsync(host, runId, 1, "Running");

        await AssertBrokenAsync<OnlyAuthorCanDecideAboutPlanRule>(() => host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.LaptopId)));
        await host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.PhoneId));
        var ended = await WaitForEndAsync(host, runId);
        await host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.LaptopId, "\"late\""));

        Assert.Equal("Cancelled", ended.Status);
        var run = await RunAsync(host, scenario, runId);
        Assert.Equal("Cancelled", run.Status);
        Assert.Equal(["Completed", "Cancelled", "Cancelled"], run.Steps.Select(s => s.Status));
        Assert.Single(host.Dispatcher.Deliveries);
    }

    [Fact]
    public async Task OnlyTheClientOfTheStepAnswersAndOnlyOnce()
    {
        var (host, scenario, runId) = await ApprovedPhotoRunAsync();
        await using var _ = host;
        var photo = await host.Dispatcher.WaitForDeliveryAsync(1);
        await WaitForStepAsync(host, runId, 1, "Running");

        await AssertBrokenAsync<ResultMustComeFromStepParticipantRule>(() =>
            host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.PhoneId, "\"photo\"")));
        await Assert.ThrowsAsync<EntityNotFoundException>(() =>
            host.ExecuteAsync(new CompletePlanStepCommand(Guid.NewGuid(), scenario.LaptopId, "\"photo\"")));

        await host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.LaptopId, "\"photo\""));
        await AssertBrokenAsync<PlanStepMustBeWaitingForResultRule>(() =>
            host.ExecuteAsync(new CompletePlanStepCommand(photo.StepId, scenario.LaptopId, "\"again\"")));
        await AssertBrokenAsync<PlanStepMustBeWaitingForResultRule>(() =>
            host.ExecuteAsync(new FailPlanStepCommand(photo.StepId, scenario.LaptopId, "late error")));

        Assert.Equal("\"photo\"", (await RunAsync(host, scenario, runId)).Steps[0].ResultJson);
    }

    private static async Task AssertBrokenAsync<TRule>(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<BuisnessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
    }
}

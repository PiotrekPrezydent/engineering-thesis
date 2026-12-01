using System.Text.Json;
using Dara.Server.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAgentRun;
using Dara.Server.Modules.Orchestration.Application.AgentRuns.StartAgentRun;
using Dara.Server.Modules.Orchestration.Integration;
using Dara.Server.Modules.Orchestration.IntegrationTests.Fakes;
using Microsoft.EntityFrameworkCore;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

// prompt -> run -> the generator in the outbox loop -> a plan for the author or a failure with the reason
public class GenerateExecutionPlanTests
{
    public const string TakePhotoAlias = "BobLaptop_Camera_TakePhoto";
    public const string GetFolderAlias = "BobPhone_Photos_GetFolder";
    public const string SaveFileAlias = "BobPhone_FileTools_SaveFile";

    // a photo from the laptop saved in the photos folder of the phone
    public static ScriptedRound[] PhotoPlan =>
    [
        Calls((TakePhotoAlias, """{"quality":90}"""), (GetFolderAlias, "{}")),
        Calls((SaveFileAlias, """{"path":"{{result:2}}/photo.jpg","content":"{{result:1}}"}""")),
        Text("The photo will be saved on the phone.")
    ];

    public static async Task<Guid> StartAsync(OrchestrationModuleHost host, PlanningScenario scenario, string prompt = "/prompt save a photo")
    {
        var messageId = Guid.NewGuid();
        await host.ExecuteAsync(new StartAgentRunCommand(messageId, scenario.GroupId, scenario.PhoneId, prompt));
        var started = await host.WaitForPublishedAsync<AgentRunStartedIntegrationEvent>(e => e.MessageId == messageId, "run started");
        return started.AgentRunId;
    }

    [Fact]
    public async Task PromptGivesAPlanWithStepsOfTheDevicesForTheAuthor()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var created = await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        Assert.Equal((scenario.GroupId, scenario.PhoneId), (created.GroupId, created.AuthorId));
        Assert.Equal(
        [
            (1, "Bob-Laptop", "Camera.TakePhoto", """{"quality":90}"""),
            (2, "Bob-Phone", "Photos.GetFolder", "{}"),
            (3, "Bob-Phone", "FileTools.SaveFile", """{"path":"{{result:2}}/photo.jpg","content":"{{result:1}}"}""")
        ], created.Steps.Select(s => (s.Number, s.ParticipantName, s.FunctionName, s.ArgumentsJson)));
        Assert.Equal([scenario.TakePhotoId, scenario.GetPhotosFolderId, scenario.SaveFileId], created.Steps.Select(s => s.ToolId));

        var run = await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId, scenario.PhoneId));
        Assert.NotNull(run);
        Assert.Equal("AwaitingApproval", run.Status);
        Assert.Equal(created.Steps.Select(s => s.StepId), run.Steps.Select(s => s.StepId));
        Assert.All(run.Steps, s => Assert.Equal(("Pending", null, null), (s.Status, s.SentArgumentsJson, s.ResultJson)));
        Assert.Null(await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId, scenario.LaptopId)));

        Assert.Equal([(PlanningScenario.ApiKey, PlanningScenario.ModelName, (Uri?)null)], host.Model.CreatedClients);
    }

    [Fact]
    public async Task AnswerWithoutAPlanReachesTheAuthorAsAFailure()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("Which photo?"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var failed = await host.WaitForPublishedAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failure");

        Assert.Equal("the model answered without a plan: Which photo?", failed.Reason);
        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Equal("PlanGenerationFailed", run.Status.Value);
        Assert.Null(run.Plan);
    }

    [Fact]
    public async Task RepeatedGenerationDoesNotCallTheModelAgain()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken, PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await StartAsync(host, scenario);
        await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId));

        Assert.Single(host.Model.CreatedClients);
        Assert.Single(host.Published.OfType<ExecutionPlanCreatedIntegrationEvent>());
    }

    [Fact]
    public async Task ApiKeyIsNeitherInEventsNorInTheOutboxNorInTheRun()
    {
        await using var host = await OrchestrationModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Throws(new InvalidOperationException($"bad key {PlanningScenario.ApiKey}")));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var failed = await host.WaitForPublishedAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failure");

        Assert.Equal("the model provider failed: bad key ***", failed.Reason);
        var events = host.Published.Select(e => JsonSerializer.Serialize(e, e.GetType()));
        var outbox = await host.ReadAsync(async readModel => await readModel.Query<OutboxMessage>().Select(m => m.Content).ToListAsync());
        var runs = (await scenario.ReadRunsAsync(host)).Select(r => JsonSerializer.Serialize(new { r.Settings, r.FailureReason }));

        Assert.NotEmpty(outbox);
        Assert.All(events.Concat(outbox).Concat(runs), text => Assert.DoesNotContain(PlanningScenario.ApiKey, text));
    }
}

using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Modules.Groups.Application.AgentRuns.Commands.GenerateExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// prompt -> run -> the generator in the internal commands loop -> a plan for the author, a text answer or a failure with the reason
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

    public static async Task<Guid> StartAsync(GroupsModuleHost host, PlanningScenario scenario, string prompt = "save a photo")
    {
        var sent = await StartAgentRunTests.SendAsync(host, scenario, scenario.PhoneId, MessageChannel.Agent, prompt);
        return sent.AgentRunId!.Value;
    }

    [Fact]
    public async Task PromptGivesAPlanWithStepsOfTheDevicesForTheAuthor()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var created = await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        Assert.Equal((scenario.GroupId, scenario.PhoneId), (created.GroupId, created.AuthorId));
        var run = await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId));
        Assert.NotNull(run);
        Assert.Equal("AwaitingApproval", run.Status);
        Assert.Equal("save a photo", run.Prompt);
        Assert.Equal(
        [
            (1, "Bob-Laptop", "Camera.TakePhoto"),
            (2, "Bob-Phone", "Photos.GetFolder"),
            (3, "Bob-Phone", "FileTools.SaveFile")
        ], run.Steps.Select(s => (s.Number, s.ExecutorName, s.MethodKey)));
        Assert.Contains("{{result:2}}/photo.jpg", run.Steps[2].ArgumentsJson);
        Assert.All(run.Steps, s => Assert.Equal(("Pending", null, null), (s.Status, s.SentArgumentsJson, s.ResultJson)));
        // three rounds of the model
        Assert.Equal((3 * RoundInputTokens, 3 * RoundOutputTokens), (run.InputTokens, run.OutputTokens));

        // the key was read from the account of the owner and decrypted right before the call
        Assert.Equal([(PlanningScenario.ApiKey, PlanningScenario.ModelName, (Uri?)null)], host.Model.CreatedClients);
    }

    [Fact]
    public async Task AnswerWithoutCallsCompletesTheRunWithoutAPlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("Which photo?"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var ended = await host.WaitForPublishedAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "run ended");

        Assert.Equal("Completed", ended.Status);
        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Null(run.Plan);
        Assert.Equal(RoundInputTokens, run.TokenUsage.InputTokens);
    }

    [Fact]
    public async Task RepeatedGenerationDoesNotCallTheModelAgain()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await StartAsync(host, scenario);
        await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId));

        Assert.Single(host.Model.CreatedClients);
        Assert.Single(host.Published.OfType<ExecutionPlanCreatedIntegrationEvent>());
    }

    [Fact]
    public async Task ApiKeyIsNeitherInEventsNorInTheOutboxNorInTheRunNorInTheDatabase()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Throws(new InvalidOperationException($"bad key {PlanningScenario.ApiKey}")));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await StartAsync(host, scenario);
        var failed = await host.WaitForPublishedAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failure");

        Assert.Equal("the model provider failed: bad key ***", failed.Reason);
        var events = host.Published.Select(e => JsonSerializer.Serialize(e, e.GetType()));
        var outbox = await host.ReadAsync(async readModel => await readModel.Query<OutboxMessage>().Select(m => m.Content).ToListAsync());
        var runs = (await scenario.ReadRunsAsync(host)).Select(r => JsonSerializer.Serialize(new { r.Configuration, r.FailureReason }));
        var keys = await host.ReadAsync(async readModel => await readModel.Query<AgentOwner>().Include(o => o.ApiKeys)
            .SelectMany(o => o.ApiKeys).ToListAsync());

        Assert.NotEmpty(outbox);
        Assert.All(events.Concat(outbox).Concat(runs), text => Assert.DoesNotContain(PlanningScenario.ApiKey, text));
        Assert.DoesNotContain(PlanningScenario.ApiKey, Assert.Single(keys).EncryptedKey.CipherText);
    }
}

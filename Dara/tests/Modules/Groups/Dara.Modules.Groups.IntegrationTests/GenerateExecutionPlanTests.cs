using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Application.Members.InternalCommands.RenameMember;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Workers;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// prompt -> run -> the generator in the internal commands loop -> a plan for the author, a text answer or a failure with the reason
public class GenerateExecutionPlanTests
{
    [Fact]
    public async Task PromptGivesAPlanWithStepsOfTheDevicesForTheAuthor()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        var created = await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        Assert.Equal(scenario.PhoneId, created.AuthorId);
        Assert.Contains(scenario.PhoneId, created.ParticipantIds);
        var run = await host.QueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(runId, scenario.PhoneId));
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

    // the author approves what runs on which device, and names need not be unique; eve's phone is not connected, so the run
    // itself does not know it
    [Fact]
    public async Task StepsTellDevicesOfOneNameApart()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        await host.ExecuteAsync(new RenameMemberCommand(scenario.StrangerId, 1, "bob-phone"));
        await scenario.JoinAsync(host, scenario.StrangerId);
        host.Connections.Disconnect(scenario.StrangerId);

        var runId = await scenario.PlanAsync(host);

        var bobsPhone = $"Bob-Phone #{scenario.PhoneId.ToString("N")[..8]}";
        var evesPhone = $"bob-phone #{scenario.StrangerId.ToString("N")[..8]}";
        var run = await PlanningScenario.GetRunAsync(host, runId, scenario.LaptopId);
        Assert.Equal([("Bob-Laptop", true), (bobsPhone, true), (bobsPhone, true)], run.Steps.Select(s => (s.ExecutorName, s.ExecutorIsMine)));
        Assert.Equal(["Bob-Laptop", bobsPhone], run.Tools.Select(t => t.MemberName).Distinct().Order());
        // the list of members says the same
        var members = (await scenario.GetGroupAsync(host, scenario.PhoneId))!.Members;
        Assert.Equal([("Bob-Laptop", scenario.LaptopId), (bobsPhone, scenario.PhoneId), (evesPhone, scenario.StrangerId)],
            members.OrderBy(m => m.Name, StringComparer.Ordinal).Select(m => (m.Name, m.MemberId)));

        // eve reads the same steps, none of the devices is hers
        var asEve = await PlanningScenario.GetRunAsync(host, runId, scenario.StrangerId);
        Assert.All(asEve.Steps, s => Assert.False(s.ExecutorIsMine));
    }

    [Fact]
    public async Task AnswerWithoutCallsCompletesTheRunWithoutAPlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("Which photo?"));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        var ended = await host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == runId, "run ended");

        Assert.Equal("Completed", ended.Status);
        var run = Assert.Single(await scenario.ReadRunsAsync(host));
        Assert.Null(run.Plan);
        Assert.Equal(RoundInputTokens, run.TokenUsage.InputTokens);
    }

    [Fact]
    public async Task RepeatedGenerationDoesNotCallTheModelAgain()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "plan created");

        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId, scenario.BobId));

        Assert.Single(host.Model.CreatedClients);
        Assert.Single(host.Published.Of<ExecutionPlanCreatedIntegrationEvent>());
    }

    // an empty message would say nothing to the author, the tokens of the answer are still paid for
    [Fact]
    public async Task ModelThatAnswersWithNothingFailedToPlan()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("  "));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        await host.Published.WaitForAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "the failure of the plan");

        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("PlanGenerationFailed", "the model answered with no text"), (run.Status, run.FailureReason));
        Assert.Equal((RoundInputTokens, RoundOutputTokens), (run.InputTokens, run.OutputTokens));
    }

    // whatever keeps the plan away, the author learns that it will not come and gets the place of the run back
    [Fact]
    public async Task RunWithoutAPlanForTenMinutesFailsAndItsLatePlanChangesNothing()
    {
        var model = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = new WorkerClock(new PlanGenerationTimeoutOptions().CheckInterval);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            new GroupsHostSettings(ModelTimeoutSeconds: 60, PlanClock: clock), WaitsFor(model.Task, Calls((PlanningScenario.GetFolderAlias, "{}"))) with { OnItsWay = true });
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 1, "the generation waits for the model");

        await clock.AdvancePastCheckAsync(TimeSpan.FromMinutes(9.5));
        Assert.Equal("PlanGenerating", (await PlanningScenario.GetRunAsync(host, runId)).Status);

        await clock.AdvancePastCheckAsync(TimeSpan.FromMinutes(1));
        await host.Published.WaitForAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "the failure of the plan");
        model.SetResult();
        await host.WaitForEmptyQueuesAsync();

        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("PlanGenerationFailed", "the server did not get a plan in time"), (run.Status, run.FailureReason));
        Assert.Empty(run.Steps);
        // the owner of the key pays for an answer that was on its way
        Assert.NotEqual(0, run.InputTokens);
    }

    [Fact]
    public async Task ApiKeyIsNeitherInEventsNorInTheOutboxNorInTheRunNorInTheDatabase()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Throws(new InvalidOperationException($"bad key {PlanningScenario.ApiKey}")));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        var failed = await host.Published.WaitForAsync<ExecutionPlanGenerationFailedIntegrationEvent>(e => e.AgentRunId == runId, "failure");

        Assert.Equal("the model provider failed", failed.Reason);
        var events = host.Published.All.Select(e => JsonSerializer.Serialize(e, e.GetType()));
        var outbox = await host.ReadAsync(async readModel => await readModel.Query<OutboxMessage>().Select(m => m.Content).ToListAsync());
        var runs = (await scenario.ReadRunsAsync(host)).Select(r => JsonSerializer.Serialize(new { r.Configuration, r.FailureReason }));
        var keys = await host.ReadAsync(async readModel => await readModel.Query<AgentOwner>().Include(o => o.ApiKeys)
            .SelectMany(o => o.ApiKeys).ToListAsync());

        Assert.NotEmpty(outbox);
        Assert.All(events.Concat(outbox).Concat(runs), text => Assert.DoesNotContain(PlanningScenario.ApiKey, text));
        Assert.DoesNotContain(PlanningScenario.ApiKey, Assert.Single(keys).EncryptedKey.CipherText);
    }
}

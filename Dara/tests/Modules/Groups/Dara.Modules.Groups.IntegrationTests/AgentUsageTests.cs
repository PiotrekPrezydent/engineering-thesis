using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.AgentOwners.Commands.ChangeAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.GenerateExecutionPlan;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// every answer of the model costs the account of the group owner, also when nobody could use it
public class AgentUsageTests
{
    [Fact]
    public async Task RunsAreAddedUpForEachConfigurationKeyAndModel()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, [.. PlanningScenario.PhotoPlan, Text("hello"), Text("hello")]);
        var scenario = await PlanningScenario.CreateAsync(host);
        Assert.Empty(await GetUsageAsync(host, scenario.BobId));

        // three answers for a plan of the laptop and one for a text
        await scenario.PlanAsync(host, authorId: scenario.LaptopId);
        await scenario.AnswerAsync(host);
        var otherKeyId = await host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(scenario.BobId, "second", "google", "another-key"));
        await host.ExecuteAsync(new ChangeAgentConfigurationCommand(scenario.BobId, scenario.ConfigurationId, "default", "google", "a-newer-model", otherKeyId, null, ""));
        await scenario.AnswerAsync(host);

        Assert.Equal(
        [
            new AgentUsageDto(scenario.ConfigurationId, otherKeyId, "google", "a-newer-model", 1, RoundInputTokens, RoundOutputTokens),
            new AgentUsageDto(scenario.ConfigurationId, scenario.ApiKeyId, "google", PlanningScenario.ModelName, 2, 4 * RoundInputTokens, 4 * RoundOutputTokens)
        ], await GetUsageAsync(host, scenario.BobId));
        Assert.Empty(await GetUsageAsync(host, scenario.EveId));
    }

    [Fact]
    public async Task AnswersBeforeAFailureAreCounted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            Calls((PlanningScenario.TakePhotoAlias, "{}")), Throws(new InvalidOperationException("down")));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal("PlanGenerationFailed", (await PlanningScenario.GetRunAsync(host, runId)).Status);
        await AssertRoundsAsync(host, scenario, 1);
    }

    [Fact]
    public async Task AnswersBeforeTheTimeLimitAreCounted()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 1),
            Calls((PlanningScenario.TakePhotoAlias, "{}")), WaitsFor(new TaskCompletionSource().Task, Text("too late")));
        var scenario = await PlanningScenario.CreateAsync(host);

        var runId = await scenario.StartRunAsync(host);
        await host.WaitForEmptyQueuesAsync();

        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal("PlanGenerationFailed", run.Status);
        Assert.Contains("1 s", run.FailureReason);
        await AssertRoundsAsync(host, scenario, 1);
    }

    [Fact]
    public async Task AnswerThatCameAfterTheCancelIsCountedAndNotUsed()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 60),
            WaitsFor(gate.Task, Text("too late")) with { OnItsWay = true });
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 1, "the question to the model");

        await host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.PhoneId));
        gate.SetResult();
        await host.WaitForEmptyQueuesAsync();

        Assert.Equal("Cancelled", (await PlanningScenario.GetRunAsync(host, runId)).Status);
        Assert.DoesNotContain("too late", (await scenario.GetMessagesAsync(host)).Items.Select(m => m.Content.Text));
        await AssertRoundsAsync(host, scenario, 1);
    }

    // the queue may give the same command twice
    [Fact]
    public async Task RepeatedCommandCostsNothing()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, Text("hello"), Text("hello again"));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.AnswerAsync(host);

        await host.ExecuteAsync(new GenerateExecutionPlanCommand(runId));

        Assert.Single(host.Model.Client.Requests);
        await AssertRoundsAsync(host, scenario, 1);
    }

    private static async Task AssertRoundsAsync(GroupsModuleHost host, PlanningScenario scenario, int rounds) =>
        Assert.Equal([new AgentUsageDto(scenario.ConfigurationId, scenario.ApiKeyId, "google", PlanningScenario.ModelName, 1, rounds * RoundInputTokens, rounds * RoundOutputTokens)],
            await GetUsageAsync(host, scenario.BobId));

    private static Task<List<AgentUsageDto>> GetUsageAsync(GroupsModuleHost host, Guid userId) =>
        host.QueryAsync<GetAgentUsageQuery, List<AgentUsageDto>>(new GetAgentUsageQuery(userId));
}

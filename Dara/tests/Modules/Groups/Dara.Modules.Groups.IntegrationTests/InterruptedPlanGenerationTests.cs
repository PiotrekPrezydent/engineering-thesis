using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.TimeOutPlanGeneration;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// a model that nobody waits for any more is not asked further, because it keeps one of the two places for model calls; the model here
// never answers and its time limit is longer than any wait of a test
public class InterruptedPlanGenerationTests
{
    private static readonly GroupsHostSettings LongLimit = new(ModelTimeoutSeconds: 600);

    [Theory]
    [InlineData("cancelled")]
    [InlineData("author left")]
    [InlineData("group deleted")]
    public async Task EndOfTheRunInterruptsTheModelAndKeepsWhatItAlreadyCost(string end)
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, LongLimit,
            Calls((PlanningScenario.TakePhotoAlias, "{}")), NeverAnswers());
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host, authorId: scenario.LaptopId);
        await WaitForQuestionsAsync(host, 2);

        await (end switch
        {
            "cancelled" => host.ExecuteAsync(new CancelAgentRunCommand(runId, scenario.LaptopId)),
            "author left" => host.ExecuteAsync(new LeaveGroupCommand(scenario.GroupId, scenario.LaptopId)),
            _ => host.ExecuteAsync(new DeleteGroupCommand(scenario.GroupId, scenario.PhoneId))
        });

        await host.WaitForEmptyQueuesAsync();
        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("Cancelled", RoundInputTokens, RoundOutputTokens), (run.Status, run.InputTokens, run.OutputTokens));
        Assert.Empty(run.Steps);
        Assert.Empty(host.Published.Of<ExecutionPlanGenerationFailedIntegrationEvent>());
    }

    [Fact]
    public async Task RunOutOfTimeInterruptsTheModel()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, LongLimit,
            Calls((PlanningScenario.TakePhotoAlias, "{}")), NeverAnswers());
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await WaitForQuestionsAsync(host, 2);

        await host.ExecuteAsync(new TimeOutPlanGenerationCommand(runId));

        await host.WaitForEmptyQueuesAsync();
        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("PlanGenerationFailed", RoundInputTokens, RoundOutputTokens), (run.Status, run.InputTokens, run.OutputTokens));
    }

    [Fact]
    public async Task StopOfTheServerInterruptsTheModelAndThePlanIsMadeAfterTheStart()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, LongLimit,
            Calls((PlanningScenario.TakePhotoAlias, "{}")), NeverAnswers(), Calls((PlanningScenario.GetFolderAlias, "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await WaitForQuestionsAsync(host, 2);

        await host.StopWorkersAsync().WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        // the round before the stop is paid for
        var run = await PlanningScenario.GetRunAsync(host, runId);
        Assert.Equal(("PlanGenerating", RoundInputTokens, RoundOutputTokens), (run.Status, run.InputTokens, run.OutputTokens));

        await host.StartWorkersAsync();
        await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "the plan after the start");
    }

    private static ScriptedRound NeverAnswers() => WaitsFor(new TaskCompletionSource().Task, Text("too late"));

    private static Task WaitForQuestionsAsync(GroupsModuleHost host, int count) =>
        Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == count, $"question {count} to the model");
}

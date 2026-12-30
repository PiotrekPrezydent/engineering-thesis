using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

// a model that nobody waits for any more is not asked further, because it keeps one of the two places for model calls; the model here
// never answers and its time limit is longer than any wait of a test
public class InterruptedPlanGenerationTests
{
    private static readonly GroupsHostSettings LongLimit = new(ModelTimeoutSeconds: 60);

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
    public async Task StopOfTheServerInterruptsTheModelAndThePlanIsMadeAfterTheStart()
    {
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, LongLimit,
            NeverAnswers(), Calls((PlanningScenario.GetFolderAlias, "{}")));
        var scenario = await PlanningScenario.CreateAsync(host);
        var runId = await scenario.StartRunAsync(host);
        await WaitForQuestionsAsync(host, 1);

        await host.StopWorkersAsync().WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        Assert.Equal("PlanGenerating", (await PlanningScenario.GetRunAsync(host, runId)).Status);
        var command = await host.ReadAsync(read => read.Query<InternalCommand>().SingleAsync(c => c.Type == "GenerateExecutionPlanCommand"));
        Assert.Equal((null, 0), (command.ProcessedDate, command.Attempts));

        await host.StartWorkersAsync();
        await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == runId, "the plan after the start");
    }

    private static ScriptedRound NeverAnswers() => WaitsFor(new TaskCompletionSource().Task, Text("too late"));

    private static Task WaitForQuestionsAsync(GroupsModuleHost host, int count) =>
        Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == count, $"question {count} to the model");
}

using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.Modules.Groups.Integration.AgentRuns;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

public class LongInternalCommandTests
{
    [Fact]
    public async Task HeldPlanGenerationDoesNotHoldBackTheOutboxOfTheModule()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken,
            WaitsFor(gate.Task, Calls(("BobLaptop_Camera_TakePhoto", "{}"))));
        var first = await PlanningScenario.CreateAsync(host);
        var second = await PlanningScenario.CreateAsync(host);
        var firstRunId = Guid.Empty;

        try
        {
            firstRunId = await StartRunAsync(host, first);
            await GroupsModuleHost.WaitUntilAsync(() => Task.FromResult(host.Model.Client.Requests.Count == 1), "first generation waits for the model");

            // another generation runs while the first one is still waiting for the model, the limit of model calls is two
            var secondRunId = await StartRunAsync(host, second);
            Assert.NotEqual(firstRunId, secondRunId);
            Assert.False(await IsGenerationProcessedAsync(host, firstRunId));
            Assert.DoesNotContain(host.Published.OfType<ExecutionPlanCreatedIntegrationEvent>(), e => e.AgentRunId == firstRunId);
        }
        finally
        {
            gate.TrySetResult();
        }

        await host.WaitForPublishedAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == firstRunId, "plan of the first run after the model answers");
    }

    private static async Task<Guid> StartRunAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await GenerateExecutionPlanTests.StartAsync(host, scenario, "take a photo on my laptop");
        await host.WaitForPublishedAsync<AgentRunStartedIntegrationEvent>(e => e.AgentRunId == runId, "started run");
        return runId;
    }

    private static Task<bool> IsGenerationProcessedAsync(GroupsModuleHost host, Guid runId) =>
        host.ReadAsync(read => read.Query<InternalCommand>()
            .AnyAsync(c => c.Type == "GenerateExecutionPlanCommand" && c.Data.Contains(runId.ToString()) && c.ProcessedDate != null));
}

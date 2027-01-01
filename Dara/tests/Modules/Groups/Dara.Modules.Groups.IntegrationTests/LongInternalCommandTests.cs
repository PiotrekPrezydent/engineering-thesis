using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using static Dara.Modules.Groups.IntegrationTests.Fakes.ScriptedPlanningChatClient;

namespace Dara.Modules.Groups.IntegrationTests;

public class LongInternalCommandTests
{
    // every run of the server asks a provider for a plan, so a crowd of prompts must not become a crowd of questions
    [Fact]
    public async Task OnlyTwoGenerationsAskTheModelAtOnce()
    {
        var gates = Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToList();
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 600),
            [.. gates.Select(g => WaitsFor(g.Task, Text("nothing to do")))]);
        var scenarios = new List<PlanningScenario>();
        for (var i = 0; i < 3; i++)
            scenarios.Add(await PlanningScenario.CreateAsync(host));

        try
        {
            foreach (var scenario in scenarios)
                await StartRunAsync(host, scenario);
            await Eventually.WaitUntilAsync(async () => await host.ReadAsync(read => read.Query<InternalCommand>()
                .CountAsync(c => c.Type == "GenerateExecutionPlanCommand")) == 3, "three generations in the queue");

            // a command that came after them is done, so the worker went past the third generation
            await host.EventBus.PublishAsync(new ClientRenamedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, scenarios[0].StrangerId,
                scenarios[0].EveId, 1, "Renamed"));
            await Eventually.WaitUntilAsync(() => IsProcessedAsync(host, "RenameMemberCommand", scenarios[0].StrangerId), "the later command");
            // the two generations go on in the background and may ask the model a moment later
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count >= 2, "two generations wait for the model");
            Assert.Equal(2, host.Model.Client.Requests.Count);

            gates[0].SetResult();
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 3, "the third generation after the end of the first one");
        }
        finally
        {
            gates.ForEach(g => g.TrySetResult());
        }
    }

    // one account with a slow model must not take both places of the server
    [Fact]
    public async Task PlansOfOneAccountAreMadeOneAfterAnother()
    {
        var gates = Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToList();
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 600),
            [.. gates.Select(g => WaitsFor(g.Task, Text("nothing to do")))]);
        var slow = await PlanningScenario.CreateAsync(host);
        var other = await PlanningScenario.CreateAsync(host);

        try
        {
            await slow.StartRunAsync(host, "the first of the slow account");
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 1, "the first question");
            await slow.StartRunAsync(host, "the second of the slow account");
            await other.StartRunAsync(host, "the one of the other account");

            // it came last and the model is asked about it, while the second of the slow account still waits
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 2, "the question of the other account");
            Assert.Contains("the one of the other account", host.Model.Client.Requests[1].Messages[1].Text);

            gates[0].SetResult();
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 3, "the second question of the slow account");
            Assert.Contains("the second of the slow account", host.Model.Client.Requests[2].Messages[1].Text);
        }
        finally
        {
            gates.ForEach(g => g.TrySetResult());
        }
    }

    [Fact]
    public async Task HeldPlanGenerationDoesNotHoldBackTheOutboxOfTheModule()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(ModelTimeoutSeconds: 600),
            WaitsFor(gate.Task, Calls(("BobLaptop_Camera_TakePhoto", "{}"))));
        var first = await PlanningScenario.CreateAsync(host);
        var second = await PlanningScenario.CreateAsync(host);
        var firstRunId = Guid.Empty;

        try
        {
            firstRunId = await StartRunAsync(host, first);
            await Eventually.WaitUntilAsync(() => host.Model.Client.Requests.Count == 1, "first generation waits for the model");

            // the event of another run leaves the module while the first one is still waiting for the model
            var secondRunId = await StartRunAsync(host, second);
            Assert.NotEqual(firstRunId, secondRunId);
            Assert.False(await IsProcessedAsync(host, "GenerateExecutionPlanCommand", firstRunId));
            Assert.DoesNotContain(host.Published.Of<ExecutionPlanCreatedIntegrationEvent>(), e => e.AgentRunId == firstRunId);
        }
        finally
        {
            gate.TrySetResult();
        }

        await host.Published.WaitForAsync<ExecutionPlanCreatedIntegrationEvent>(e => e.AgentRunId == firstRunId, "plan of the first run after the model answers");
    }

    private static async Task<Guid> StartRunAsync(GroupsModuleHost host, PlanningScenario scenario)
    {
        var runId = await scenario.StartRunAsync(host, "take a photo on my laptop");
        await host.Published.WaitForAsync<AgentRunStartedIntegrationEvent>(e => e.AgentRunId == runId, "started run");
        return runId;
    }

    private static Task<bool> IsProcessedAsync(GroupsModuleHost host, string command, Guid id) =>
        host.ReadAsync(read => read.Query<InternalCommand>()
            .AnyAsync(c => c.Type == command && c.Data.Contains(id.ToString()) && c.ProcessedDate != null));
}

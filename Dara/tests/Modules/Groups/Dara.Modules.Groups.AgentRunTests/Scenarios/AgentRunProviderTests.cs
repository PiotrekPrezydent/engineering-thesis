using System.Text;
using System.Text.Json;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Modules.Groups.AgentRunTests.Hosting;
using Dara.Modules.Groups.AgentRunTests.Providers;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit.Sdk;
using static Dara.Modules.Groups.AgentRunTests.Scenarios.SimulatedExecutor;

namespace Dara.Modules.Groups.AgentRunTests.Scenarios;

// the agent run with a real model provider, once per slot of Dara/.env. Explicit, so a plain test run never pays for a call of
// a model; a slot with an empty key is skipped. Asserts tools, arguments and statuses, never the text of the model, and does
// not retry: a failure prints the plan (without the key) and a person runs it again
public class AgentRunProviderTests
{
    private const string PhotoValue = "photo-20261215-0042.jpg";
    private const string FolderValue = "/storage/photos";
    private const string PhotoPrompt = "Take a photo with the laptop and save it in the photos folder of the phone.";

    [Theory(Explicit = true)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task OneCallRunsToCompletion(int slot) => RunAsync(slot, async run =>
    {
        var plan = await run.PlanAsync("Set the lamp in the kitchen to 40 percent.");
        var step = Assert.Single(plan.Steps);
        Assert.Equal(HomeScenario.SetBrightness, step.MethodKey);
        AssertLampArguments(step.ArgumentsJson);

        var executor = new SimulatedExecutor(_ => Outcome.Result("true"));
        var ended = await run.ApproveAsync(executor);

        var executed = Assert.Single(executor.Executed);
        Assert.Equal(HomeScenario.SetBrightness, executed.Call.MethodKey);
        AssertLampArguments(executed.Call.ArgumentsJson);
        Assert.Equal("Completed", ended.Status);
    });

    [Theory(Explicit = true)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task ResultOfOneDeviceGoesToTheNext(int slot) => RunAsync(slot, async run =>
    {
        var plan = await run.PlanAsync(PhotoPrompt);
        AssertPhotoPlan(plan);

        var executor = new SimulatedExecutor(call => call.MethodKey switch
        {
            HomeScenario.TakePhoto => Outcome.Result(JsonSerializer.Serialize(PhotoValue)),
            HomeScenario.GetPhotosFolder => Outcome.Result(JsonSerializer.Serialize(FolderValue)),
            _ => Outcome.Result("true")
        });
        var ended = await run.ApproveAsync(executor);

        Assert.Equal("Completed", ended.Status);
        var save = Assert.Single(executor.Executed, e => e.Call.MethodKey == HomeScenario.SaveFile);
        Assert.Contains(PhotoValue, save.Call.ArgumentsJson, StringComparison.Ordinal);
        Assert.Contains(FolderValue, save.Call.ArgumentsJson, StringComparison.Ordinal);
    });

    [Theory(Explicit = true)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task FailedCallStopsTheRun(int slot) => RunAsync(slot, async run =>
    {
        var plan = await run.PlanAsync(PhotoPrompt);
        AssertPhotoPlan(plan);

        var executor = new SimulatedExecutor(_ => Outcome.Failure("the device is busy"));
        var ended = await run.ApproveAsync(executor);

        Assert.Equal("Failed", ended.Status);
        Assert.Single(executor.Executed);
        Assert.Equal(0, await CountWaitingAsync(run.Host, run.Home.MemberIds));
        Assert.All(ended.Steps.Where(s => s.Number > 1), s => Assert.Equal("Cancelled", s.Status));
    });

    [Theory(Explicit = true)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task AnswersWithoutTools(int slot) => RunAsync(slot, async run =>
    {
        var ended = await run.PromptAsync("What can you do? Answer in one sentence and do not use any device.");

        Assert.Equal("Completed", ended.Status);
        Assert.Empty(ended.Steps);
        await Eventually.WaitUntilAsync(async () => (await run.AgentChannelAsync()).Any(m => m.Author.Kind == "Agent" && m.Content.Kind == "Text"),
            "the text answer of the agent is in the agent channel", AgentRunHost.RunTimeout);
    });

    // a slot without a key is skipped, a key without a provider or a model is a mistake in Dara/.env
    private static async Task RunAsync(int number, Func<ScenarioRun, Task> scenario)
    {
        var slot = ProviderSlots.Get(number);
        Assert.SkipWhen(slot.ApiKey is null, $"{slot.VariableOf("ApiKey")} is empty, slot {number} is not checked");
        Assert.True(slot.Provider is not null, $"{slot.VariableOf("Name")} is missing for the key of slot {number}");
        Assert.True(slot.Model is not null, $"{slot.VariableOf("Model")} is missing for the key of slot {number}");

        await using var host = await AgentRunHost.StartAsync(TestContext.Current.CancellationToken);
        var run = new ScenarioRun(host, await HomeScenario.CreateAsync(host, slot));
        try
        {
            await scenario(run);
            await AssertNoKeyLeftAsync(run, slot.ApiKey!);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var report = (await ReportAsync(run, slot, exception)).Replace(slot.ApiKey!, "***", StringComparison.Ordinal);
            TestContext.Current.TestOutputHelper?.WriteLine(report);
            throw new XunitException(report);
        }
    }

    private static void AssertLampArguments(string argumentsJson)
    {
        using var arguments = JsonDocument.Parse(argumentsJson);
        Assert.Contains("kitchen", Value(arguments.RootElement, "room"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("40", Value(arguments.RootElement, "level"));
    }

    // the photo and the folder before the save, the save refers to both results
    private static void AssertPhotoPlan(AgentRunDto plan)
    {
        var photo = Assert.Single(plan.Steps, s => s.MethodKey == HomeScenario.TakePhoto);
        var folder = Assert.Single(plan.Steps, s => s.MethodKey == HomeScenario.GetPhotosFolder);
        var save = Assert.Single(plan.Steps, s => s.MethodKey == HomeScenario.SaveFile);
        Assert.True(save.Number > photo.Number && save.Number > folder.Number, "the save comes after the photo and the folder");
        Assert.Contains($"{{{{result:{photo.Number}}}}}", save.ArgumentsJson, StringComparison.Ordinal);
        Assert.Contains($"{{{{result:{folder.Number}}}}}", save.ArgumentsJson, StringComparison.Ordinal);
    }

    private static string Value(JsonElement arguments, string name)
    {
        if (!arguments.TryGetProperty(name, out var value))
            return "";

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();
    }

    // the key stays in memory and in the encrypted field of the account: not in the events, the outbox, the snapshot of the
    // configuration of the run, its failure reason or the messages; Contains, because DoesNotContain would print the key
    private static async Task AssertNoKeyLeftAsync(ScenarioRun run, string key)
    {
        var text = new StringBuilder();
        text.AppendLine(run.Host.PublishedJson());
        text.AppendJoin('\n', await run.Host.ReadAsync(async read => await read.Query<OutboxMessage>().Select(m => m.Content).ToListAsync()));
        text.AppendLine(JsonSerializer.Serialize(await run.AgentChannelAsync()));
        if (run.RunId is { } runId)
        {
            var id = new AgentRunId(runId);
            var stored = await run.Host.ReadAsync(async read => await read.Query<AgentRun>().SingleAsync(r => r.Id == id));
            text.AppendLine(JsonSerializer.Serialize(stored.Configuration));
            text.AppendLine(JsonSerializer.Serialize(await run.Host.GetRunAsync(runId)));
        }

        Assert.False(text.ToString().Contains(key, StringComparison.Ordinal), "the api key is in the events, the outbox, the run or the messages");
    }

    // the slot, the run and its plan as the module has them; the caller cuts the key out
    private static async Task<string> ReportAsync(ScenarioRun run, ProviderSlot slot, Exception exception)
    {
        var report = new StringBuilder();
        report.AppendLine($"{exception.GetType().Name}: {exception.Message}");
        report.AppendLine(slot.ToString());
        if (run.RunId is not { } runId)
            return report.AppendLine("no run started").ToString();

        var agentRun = await run.Host.GetRunAsync(runId);
        report.AppendLine($"run {agentRun.Status} ({agentRun.ProviderName} {agentRun.ModelName}, tokens {agentRun.InputTokens}/{agentRun.OutputTokens})"
                          + (agentRun.FailureReason is null ? "" : $": {agentRun.FailureReason}"));
        if (agentRun.Steps.Count == 0)
            report.AppendLine("no plan");

        foreach (var step in agentRun.Steps.OrderBy(s => s.Number))
        {
            report.AppendLine($"{step.Number}. {step.ExecutorName} {step.MethodKey} {step.ArgumentsJson} -> {step.Status}"
                              + (step.SentArgumentsJson is null ? "" : $", sent {step.SentArgumentsJson}")
                              + (step.ResultJson is null ? "" : $", result {step.ResultJson}")
                              + (step.FailureReason is null ? "" : $", failure {step.FailureReason}"));
        }

        return report.ToString();
    }

    // one scenario on one slot: the host, the home group and the run its prompt started
    private sealed class ScenarioRun(AgentRunHost host, HomeScenario home)
    {
        public AgentRunHost Host { get; } = host;
        public HomeScenario Home { get; } = home;
        public Guid? RunId { get; private set; }

        // the run once the model planned or answered
        public async Task<AgentRunDto> PromptAsync(string text)
        {
            RunId = await Home.PromptAsync(Host, text);
            return await Host.WaitForRunAsync(RunId.Value, "AwaitingApproval");
        }

        public async Task<AgentRunDto> PlanAsync(string text)
        {
            var run = await PromptAsync(text);
            Assert.Equal("AwaitingApproval", run.Status);
            return run;
        }

        public async Task<AgentRunDto> ApproveAsync(SimulatedExecutor executor)
        {
            await Host.ExecuteAsync(new ApproveExecutionPlanCommand(RunId!.Value, Home.PhoneId));
            return await executor.RunUntilEndedAsync(Host, RunId.Value, Home.MemberIds);
        }

        public async Task<List<Application.GroupMessages.Queries.Dtos.GroupMessageDto>> AgentChannelAsync()
        {
            var page = await Host.QueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(
                new GetGroupMessagesQuery(Home.GroupId, nameof(MessageChannel.Agent), null, 200));
            return page.Items;
        }
    }
}

using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;
using Dara.Modules.Groups.Integration.AgentRuns;
using Dara.Modules.Groups.Integration.MemberToolCalls;
using Dara.Modules.Groups.IntegrationTests.Fakes;
using Dara.Testing;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.IntegrationTests;

// the module with a run whose photo plan waits for the decision of its author, the phone
public sealed class PlannedRun : IAsyncDisposable
{
    public required GroupsModuleHost Host { get; init; }
    public required PlanningScenario Scenario { get; init; }
    public required Guid Id { get; init; }

    public Guid PhoneId => Scenario.PhoneId;
    public Guid LaptopId => Scenario.LaptopId;

    public static async Task<PlannedRun> CreateAsync(TimeProvider? timeoutClock = null, ScriptedRound[]? plan = null)
    {
        var host = await GroupsModuleHost.StartAsync(TestContext.Current.CancellationToken, new GroupsHostSettings(timeoutClock),
            plan ?? PlanningScenario.PhotoPlan);
        var scenario = await PlanningScenario.CreateAsync(host);
        return new PlannedRun { Host = host, Scenario = scenario, Id = await scenario.PlanAsync(host) };
    }

    public Task ApproveAsync() => Host.ExecuteAsync(new ApproveExecutionPlanCommand(Id, PhoneId));

    public Task<AgentRunDto> GetAsync() => PlanningScenario.GetRunAsync(Host, Id);

    public async Task<List<string>> GetStepStatusesAsync() => (await GetAsync()).Steps.Select(s => s.Status).ToList();

    public async Task<ToolCallDto> GetCallAsync(Guid toolCallId) =>
        (await Host.QueryAsync<GetToolCallQuery, ToolCallDto?>(new GetToolCallQuery(toolCallId)))!;

    public Task<List<AssignedToolCallDto>> GetInboxAsync(Guid deviceId) =>
        Host.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(deviceId));

    // a device learns about its call from the event and then reads its inbox
    public async Task<AssignedToolCallDto> WaitForCallAsync(Guid deviceId, string methodKey)
    {
        var call = await Eventually.WaitForAsync(async () =>
            (await GetInboxAsync(deviceId)).SingleOrDefault(c => c.MethodKey == methodKey), $"the call of {methodKey}");
        await Host.Published.WaitForAsync<ToolCallAssignedIntegrationEvent>(
            e => e.ToolCallId == call.ToolCallId && e.MemberId == deviceId && e.AgentRunId == Id, $"the event with the call of {methodKey}");
        return call;
    }

    public async Task<AssignedToolCallDto> AnswerAsync(Guid deviceId, string methodKey, string resultJson)
    {
        var call = await WaitForCallAsync(deviceId, methodKey);
        await Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, deviceId, true, resultJson, null));
        return call;
    }

    public Task<AgentRunEndedIntegrationEvent> WaitForEndAsync() =>
        Host.Published.WaitForAsync<AgentRunEndedIntegrationEvent>(e => e.AgentRunId == Id, "the end of the run");

    // the author learns the reason, there is no answer and no device has anything left to do
    public async Task AssertFailedAsync(string? reason, string[] stepStatuses)
    {
        var ended = await WaitForEndAsync();
        await Host.WaitForEmptyQueuesAsync();
        Assert.Equal(("Failed", PhoneId), (ended.Status, ended.AuthorId));
        Assert.False(string.IsNullOrWhiteSpace(ended.FailureReason));
        if (reason is not null)
            Assert.Contains(reason, ended.FailureReason);

        var run = await GetAsync();
        Assert.Equal(("Failed", ended.FailureReason, null), (run.Status, run.FailureReason, run.Answer));
        Assert.Equal(stepStatuses, run.Steps.Select(s => s.Status));
        Assert.Empty(await GetInboxAsync(LaptopId));
        Assert.Empty(await GetInboxAsync(PhoneId));
    }

    // the first step was in progress; the device that works on it cannot answer any more
    public async Task AssertStoppedAsync(AssignedToolCallDto call)
    {
        Assert.Equal("Cancelled", (await WaitForEndAsync()).Status);
        await Eventually.WaitUntilAsync(async () => (await GetStepStatusesAsync()).All(s => s == "Cancelled"), "every step cancelled");
        Assert.Empty(await GetInboxAsync(LaptopId));

        await AssertBrokenAsync<ToolCallMustBeWaitingRule>(() =>
            Host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, LaptopId, true, "\"late\"", null)));
        Assert.Equal("Cancelled", (await GetCallAsync(call.ToolCallId)).Status);
        await Host.WaitForEmptyQueuesAsync();
        Assert.Equal("Cancelled", (await GetAsync()).Status);
        Assert.Single(Host.Published.Of<ToolCallAssignedIntegrationEvent>());
    }

    public ValueTask DisposeAsync() => Host.DisposeAsync();
}

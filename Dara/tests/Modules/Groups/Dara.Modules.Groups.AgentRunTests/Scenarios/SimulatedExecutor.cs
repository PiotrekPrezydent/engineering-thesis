using Dara.Modules.Groups.AgentRunTests.Hosting;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;

namespace Dara.Modules.Groups.AgentRunTests.Scenarios;

// the devices of a scenario: they take the calls from their inboxes and send back fixed results or an error instead of running
// a plugin; the answer depends on the method and on how many calls came before
public sealed class SimulatedExecutor
{
    public sealed record Outcome(bool Succeeded, string? ResultJson, string? Error)
    {
        public static Outcome Result(string resultJson) => new(true, resultJson, null);
        public static Outcome Failure(string error) => new(false, null, error);
    }

    public sealed record ExecutedCall(Guid MemberId, AssignedToolCallDto Call);

    private readonly Func<AssignedToolCallDto, int, Outcome> _answer;
    private readonly List<ExecutedCall> _executed = new();

    public SimulatedExecutor(Func<AssignedToolCallDto, int, Outcome> answer)
    {
        _answer = answer;
    }

    public IReadOnlyList<ExecutedCall> Executed => _executed;

    // answers every call of the members until the run ends
    public async Task<AgentRunDto> RunUntilEndedAsync(AgentRunHost host, Guid runId, IReadOnlyList<Guid> memberIds)
    {
        var run = await host.GetRunAsync(runId);
        await AgentRunHost.WaitUntilAsync(async () =>
        {
            await AnswerWaitingCallsAsync(host, memberIds);
            run = await host.GetRunAsync(runId);
            return AgentRunHost.HasEnded(run);
        }, "the approved run ends");

        return run;
    }

    // the calls still waiting in the inboxes of the members
    public static async Task<int> CountWaitingAsync(AgentRunHost host, IReadOnlyList<Guid> memberIds)
    {
        var count = 0;
        foreach (var memberId in memberIds)
            count += (await host.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(memberId))).Count;

        return count;
    }

    private async Task AnswerWaitingCallsAsync(AgentRunHost host, IReadOnlyList<Guid> memberIds)
    {
        foreach (var memberId in memberIds)
        {
            var calls = await host.QueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(new GetAssignedToolCallsQuery(memberId));
            foreach (var call in calls)
            {
                var outcome = _answer(call, _executed.Count);
                _executed.Add(new ExecutedCall(memberId, call));
                await host.ExecuteAsync(new ReportToolCallResultCommand(call.ToolCallId, memberId, outcome.Succeeded, outcome.ResultJson,
                    outcome.Error));
            }
        }
    }
}

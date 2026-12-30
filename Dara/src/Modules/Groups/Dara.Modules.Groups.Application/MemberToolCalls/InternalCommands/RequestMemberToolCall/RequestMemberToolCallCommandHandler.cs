using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.RequestMemberToolCall;

// fills the results of the earlier calls into the arguments and saves the step as requested together with the new call, so the
// executor learns about the call only after both are saved
internal class RequestMemberToolCallCommandHandler : ICommandHandler<RequestMemberToolCallCommand>
{
    private readonly IAgentRunRepository _agentRuns;
    private readonly IMemberToolCallRepository _toolCalls;
    private readonly IReadModel _readModel;
    private readonly TimeProvider _timeProvider;

    public RequestMemberToolCallCommandHandler(IAgentRunRepository agentRuns, IMemberToolCallRepository toolCalls, IReadModel readModel,
        TimeProvider timeProvider)
    {
        _agentRuns = agentRuns;
        _toolCalls = toolCalls;
        _readModel = readModel;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RequestMemberToolCallCommand command)
    {
        var runId = new AgentRunId(command.AgentRunId);
        var agentRun = await _agentRuns.GetByIdAsync(runId);
        var toolCallId = new MemberToolCallId(command.ToolCallId);

        // a repeated command, a cancelled or failed run: nothing to request
        if (!agentRun.CanRequestStep(toolCallId))
            return;

        // membership is checked with every step, the plan was approved for the group as it was then
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        agentRun.AbortWithoutMembers(await _readModel.FindActiveMemberIdsAsync(agentRun.GroupId), now);
        if (!agentRun.CanRequestStep(toolCallId))
            return;

        var results = await _readModel.Query<MemberToolCall>()
            .Where(c => c.AgentRunId == runId && c.Status == MemberToolCallStatus.Completed)
            .Select(c => new { c.Id, c.ResultJson })
            .ToListAsync();

        // null when a value filled from results did not fit, the run failed without a call
        var toolCall = agentRun.RequestStep(toolCallId, results.ToDictionary(c => c.Id, c => c.ResultJson!), now);
        if (toolCall is not null)
            await _toolCalls.AddAsync(toolCall);
    }
}

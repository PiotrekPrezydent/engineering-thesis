using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAgentRun;

public class GetAgentRunQueryHandler : IQueryHandler<GetAgentRunQuery, AgentRunDto?>
{
    private readonly IReadModel _readModel;

    public GetAgentRunQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<AgentRunDto?> HandleAsync(GetAgentRunQuery query)
    {
        var agentRun = await _readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .FirstOrDefaultAsync(r => r.Id.Match(query.AgentRunId) && r.AuthorId.Match(query.RequesterId));

        if (agentRun is null)
            return null;

        return new AgentRunDto(
            agentRun.Id.Value,
            agentRun.GroupId.Value,
            agentRun.AuthorId.Value,
            agentRun.MessageId,
            agentRun.Prompt,
            agentRun.Status.Value,
            agentRun.FailureReason,
            agentRun.StartedAt,
            agentRun.EndedAt,
            agentRun.Plan?.Steps.OrderBy(s => s.Number).Select(s => ToDto(agentRun, s)).ToList() ?? []);
    }

    private static PlanStepDto ToDto(AgentRun agentRun, PlanStep step)
    {
        var tool = PlanStepMapper.ToolOf(agentRun, step);
        return new PlanStepDto(
            step.Id.Value,
            step.Number,
            tool.ParticipantId.Value,
            tool.ParticipantName,
            tool.ToolId.Value,
            tool.Name,
            PlanStepMapper.ArgumentsJson(step.Call),
            step.Status.ToString(),
            PlanStepMapper.SentArgumentsJson(step),
            step.ResultJson,
            step.FailureReason,
            step.SentAt,
            step.EndedAt);
    }
}

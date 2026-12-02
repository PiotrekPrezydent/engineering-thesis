using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Orchestration.Domain.AgentRuns;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.AgentRuns.RejectExecutionPlan;

// the author decides about the whole plan at once
public class RejectExecutionPlanCommandHandler : ICommandHandler<RejectExecutionPlanCommand>
{
    private readonly IAgentRunRepository _repository;

    public RejectExecutionPlanCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(RejectExecutionPlanCommand command)
    {
        var agentRun = await _repository.GetByIdAsync(new AgentRunId(command.AgentRunId));
        agentRun.RejectPlan(new ParticipantId(command.DeciderId));
    }
}

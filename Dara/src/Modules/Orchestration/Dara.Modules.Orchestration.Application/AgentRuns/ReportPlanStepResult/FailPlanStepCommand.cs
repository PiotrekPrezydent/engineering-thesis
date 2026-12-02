using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Orchestration.Domain.AgentRuns;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.AgentRuns.ReportPlanStepResult;

// the function threw on the client; the first failed step stops the plan
public record FailPlanStepCommand(Guid StepId, Guid ClientId, string Error) : ICommand;

public class FailPlanStepCommandHandler : ICommandHandler<FailPlanStepCommand>
{
    private readonly IAgentRunRepository _repository;

    public FailPlanStepCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(FailPlanStepCommand command)
    {
        var stepId = new PlanStepId(command.StepId);
        var agentRun = await _repository.FindByStepIdAsync(stepId) ?? throw new EntityNotFoundException("PlanStep", stepId);

        agentRun.FailStep(stepId, new ParticipantId(command.ClientId), command.Error);
    }
}

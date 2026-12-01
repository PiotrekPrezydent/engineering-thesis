using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ReportPlanStepResult;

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

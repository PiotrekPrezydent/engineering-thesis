using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ReportPlanStepResult;

// the client answers with the step id only; null result for a function without one (TASK-ENG-046-D05)
public record CompletePlanStepCommand(Guid StepId, Guid ClientId, string? ResultJson) : ICommand;

public class CompletePlanStepCommandHandler : ICommandHandler<CompletePlanStepCommand>
{
    private readonly IAgentRunRepository _repository;

    public CompletePlanStepCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(CompletePlanStepCommand command)
    {
        var stepId = new PlanStepId(command.StepId);
        var agentRun = await _repository.FindByStepIdAsync(stepId) ?? throw new EntityNotFoundException("PlanStep", stepId);

        agentRun.CompleteStep(stepId, new ParticipantId(command.ClientId), command.ResultJson);
    }
}

using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Rules;

public class PlanStepMustExistRule : IBuisnessRule
{
    private readonly PlanStep? _step;
    private readonly PlanStepId _stepId;

    public PlanStepMustExistRule(PlanStep? step, PlanStepId stepId)
    {
        _step = step;
        _stepId = stepId;
    }

    public string Message => $"Step {_stepId.Value} is not part of this agent run";

    public bool IsBroken()
    {
        return _step is null;
    }
}

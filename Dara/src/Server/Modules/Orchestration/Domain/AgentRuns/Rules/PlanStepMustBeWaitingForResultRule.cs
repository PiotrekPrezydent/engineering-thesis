using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// a result or an error only for a step in progress, a second answer for an ended step is refused
public class PlanStepMustBeWaitingForResultRule : IBuisnessRule
{
    private readonly PlanStep _step;

    public PlanStepMustBeWaitingForResultRule(PlanStep step)
    {
        _step = step;
    }

    public string Message => $"Step {_step.Number} is {_step.Status}, it takes a result only when sent or running";

    public bool IsBroken()
    {
        return !_step.IsInProgress;
    }
}

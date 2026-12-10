using Dara.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Rules;

// a client can accept only a step the server saved as sent
public class PlanStepMustBeSentRule : IBusinessRule
{
    private readonly PlanStep _step;

    public PlanStepMustBeSentRule(PlanStep step)
    {
        _step = step;
    }

    public string Message => $"Step {_step.Number} was not sent yet";

    public bool IsBroken()
    {
        return _step.Status == PlanStepStatus.Pending;
    }
}

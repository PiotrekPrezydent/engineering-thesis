using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// a client can accept only a step the server saved as sent
public class PlanStepMustBeSentRule : IBuisnessRule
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

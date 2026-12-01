using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// steps go in the order of the model, a repeated or late send of a step is refused
public class PlanStepMustBeNextRule : IBuisnessRule
{
    private readonly PlanStep? _next;
    private readonly PlanStep _step;

    public PlanStepMustBeNextRule(PlanStep? next, PlanStep step)
    {
        _next = next;
        _step = step;
    }

    public string Message => $"Step {_step.Number} is {_step.Status}, it is not the next step to send";

    public bool IsBroken()
    {
        return _next?.Id != _step.Id;
    }
}

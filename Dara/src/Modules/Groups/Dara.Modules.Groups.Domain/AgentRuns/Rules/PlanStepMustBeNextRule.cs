using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// steps go in the order of the model, a repeated or late request of a step is refused
public class PlanStepMustBeNextRule : IBusinessRule
{
    private readonly PlanStep? _next;
    private readonly PlanStep _step;

    public PlanStepMustBeNextRule(PlanStep? next, PlanStep step)
    {
        _next = next;
        _step = step;
    }

    public string Message => $"Step {_step.Number} is {_step.Status}, it is not the next step to request";

    public bool IsBroken()
    {
        return _next?.ToolCallId != _step.ToolCallId;
    }
}

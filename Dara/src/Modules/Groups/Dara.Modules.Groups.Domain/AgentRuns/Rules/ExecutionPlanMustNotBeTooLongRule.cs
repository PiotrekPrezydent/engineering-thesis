using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

public class ExecutionPlanMustNotBeTooLongRule : IBusinessRule
{
    private readonly IReadOnlyList<ToolCall> _calls;

    public ExecutionPlanMustNotBeTooLongRule(IReadOnlyList<ToolCall> calls)
    {
        _calls = calls;
    }

    public string Message => $"The execution plan has {_calls.Count} steps, it can have at most {ExecutionPlan.MaxSteps}";

    public bool IsBroken()
    {
        return _calls.Count > ExecutionPlan.MaxSteps;
    }
}

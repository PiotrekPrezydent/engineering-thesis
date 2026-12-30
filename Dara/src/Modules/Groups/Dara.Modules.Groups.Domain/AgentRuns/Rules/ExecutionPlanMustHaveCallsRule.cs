using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// a model that answers with text only has made no plan, its text is an answer
public class ExecutionPlanMustHaveCallsRule : IBusinessRule
{
    private readonly IReadOnlyList<ToolCall> _calls;

    public ExecutionPlanMustHaveCallsRule(IReadOnlyList<ToolCall> calls)
    {
        _calls = calls;
    }

    public string Message => "The execution plan has no calls";

    public bool IsBroken()
    {
        return _calls.Count == 0;
    }
}

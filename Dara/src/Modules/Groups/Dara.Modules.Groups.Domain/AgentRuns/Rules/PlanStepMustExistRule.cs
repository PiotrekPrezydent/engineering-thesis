using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

public class PlanStepMustExistRule : IBusinessRule
{
    private readonly PlanStep? _step;
    private readonly MemberToolCallId _toolCallId;

    public PlanStepMustExistRule(PlanStep? step, MemberToolCallId toolCallId)
    {
        _step = step;
        _toolCallId = toolCallId;
    }

    public string Message => $"Tool call {_toolCallId.Value} is not part of the plan of this agent run";

    public bool IsBroken()
    {
        return _step is null;
    }
}

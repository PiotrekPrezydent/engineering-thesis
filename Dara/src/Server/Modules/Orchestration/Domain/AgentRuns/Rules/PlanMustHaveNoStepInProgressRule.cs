using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// steps run one at a time, so every result a step refers to is there when it is sent
public class PlanMustHaveNoStepInProgressRule : IBuisnessRule
{
    private readonly PlanStep? _inProgress;

    public PlanMustHaveNoStepInProgressRule(PlanStep? inProgress)
    {
        _inProgress = inProgress;
    }

    public string Message => $"Step {_inProgress?.Number} is still in progress, steps run one at a time";

    public bool IsBroken()
    {
        return _inProgress is not null;
    }
}

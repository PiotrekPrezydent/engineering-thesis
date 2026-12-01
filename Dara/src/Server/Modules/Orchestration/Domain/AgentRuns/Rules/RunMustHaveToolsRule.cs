using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// without tools the model has nothing to plan with, so it is not called at all
public class RunMustHaveToolsRule : IBuisnessRule
{
    private readonly IReadOnlyList<RunTool> _tools;

    public RunMustHaveToolsRule(IReadOnlyList<RunTool> tools)
    {
        _tools = tools;
    }

    public string Message => "No device of the group offers a tool now, the agent has nothing to plan with";

    public bool IsBroken()
    {
        return _tools.Count == 0;
    }
}

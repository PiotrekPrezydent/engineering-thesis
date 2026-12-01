using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// the same rules inside the aggregate, the run does not trust infrastructure; the message is what the model would get
public class ToolCallMustFollowRulesRule : IBuisnessRule
{
    private readonly IReadOnlyList<string> _problems;

    public ToolCallMustFollowRulesRule(IReadOnlyList<RunTool> tools, ToolCall call, IReadOnlyList<ToolCall> earlier)
    {
        _problems = ToolCallRules.Check(tools, call, earlier);
    }

    public string Message => string.Join("; ", _problems);

    public bool IsBroken()
    {
        return _problems.Count > 0;
    }
}

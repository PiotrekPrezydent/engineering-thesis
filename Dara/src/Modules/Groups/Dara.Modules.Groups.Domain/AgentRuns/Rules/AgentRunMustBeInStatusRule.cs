namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// every action is allowed only in the given statuses, so a repeated or late command cannot move the run back
public class AgentRunMustBeInStatusRule : IBusinessRule
{
    private readonly AgentRunStatus _current;
    private readonly string _action;
    private readonly IReadOnlyList<AgentRunStatus> _allowed;

    public AgentRunMustBeInStatusRule(AgentRunStatus current, string action, params AgentRunStatus[] allowed)
    {
        _current = current;
        _action = action;
        _allowed = allowed;
    }

    public string Message =>
        $"Cannot {_action}: the agent run is {_current.Value}, it must be {string.Join(" or ", _allowed.Select(s => s.Value))}";

    public bool IsBroken()
    {
        return !_allowed.Contains(_current);
    }
}

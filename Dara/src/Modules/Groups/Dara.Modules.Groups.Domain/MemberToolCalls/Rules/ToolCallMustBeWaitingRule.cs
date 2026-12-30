namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// a call ends once, a second answer and one after a timeout or a cancel are refused
public class ToolCallMustBeWaitingRule : IBusinessRule
{
    private readonly MemberToolCallStatus _status;

    public ToolCallMustBeWaitingRule(MemberToolCallStatus status)
    {
        _status = status;
    }

    public string Message => $"The tool call is already {_status}, it takes no answer";

    public bool IsBroken()
    {
        return _status != MemberToolCallStatus.Waiting;
    }
}

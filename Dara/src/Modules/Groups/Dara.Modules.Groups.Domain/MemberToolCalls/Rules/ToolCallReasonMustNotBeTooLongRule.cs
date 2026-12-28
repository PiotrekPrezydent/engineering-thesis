namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// the error of a method or the reason of a rejection, both end in front of a person and of the model
public class ToolCallReasonMustNotBeTooLongRule : IBusinessRule
{
    public const int MaxLength = 2000;

    private readonly string? _reason;

    public ToolCallReasonMustNotBeTooLongRule(string? reason)
    {
        _reason = reason;
    }

    public string Message => $"An error or a reason can have at most {MaxLength} characters";

    public bool IsBroken()
    {
        return _reason?.Length > MaxLength;
    }
}

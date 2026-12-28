using System.Text;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// a result goes back to the model and into the next steps, so a device cannot send a whole file through it
public class ToolCallResultMustNotBeTooLargeRule : IBusinessRule
{
    // bytes of utf-8
    public const int MaxLength = 256 * 1024;

    private readonly string? _resultJson;

    public ToolCallResultMustNotBeTooLargeRule(string? resultJson)
    {
        _resultJson = resultJson;
    }

    public string Message => $"A result can have at most {MaxLength} bytes";

    public bool IsBroken()
    {
        return _resultJson is not null && Encoding.UTF8.GetByteCount(_resultJson) > MaxLength;
    }
}

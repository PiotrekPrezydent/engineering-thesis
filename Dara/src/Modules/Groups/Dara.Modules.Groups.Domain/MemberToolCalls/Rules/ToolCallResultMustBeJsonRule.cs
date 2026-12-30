using System.Text.Json;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// null is a method without a result
public class ToolCallResultMustBeJsonRule : IBusinessRule
{
    private readonly string? _resultJson;

    public ToolCallResultMustBeJsonRule(string? resultJson)
    {
        _resultJson = resultJson;
    }

    public string Message => "A result must be json";

    public bool IsBroken()
    {
        if (_resultJson is null)
            return false;

        try
        {
            using var _ = JsonDocument.Parse(_resultJson);
            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }
}

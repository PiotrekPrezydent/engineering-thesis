using System.Text.Json;

namespace Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

// null is a method without a result; a text with half of a surrogate pair cannot go into a template
public class ToolCallResultMustBeJsonRule : IBusinessRule
{
    private readonly string? _resultJson;

    public ToolCallResultMustBeJsonRule(string? resultJson)
    {
        _resultJson = resultJson;
    }

    public string Message => "A result must be json with valid text";

    public bool IsBroken()
    {
        if (_resultJson is null)
            return false;

        try
        {
            using var document = JsonDocument.Parse(_resultJson);
            if (document.RootElement.ValueKind == JsonValueKind.String)
                document.RootElement.GetString();

            return false;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return true;
        }
    }
}

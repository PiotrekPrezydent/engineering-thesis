using System.Text.Json;

namespace Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

// turns the json value of one argument from the model into its source, finding "{{result:N}}" references
public static class ArgumentSourceParser
{
    public static ArgumentSource Parse(string json)
    {
        string? text;
        try
        {
            using var document = JsonDocument.Parse(json);
            text = document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString() : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // the rules tell the model that the value is not valid json or, with half of a surrogate pair, no text
            return new LiteralSource(json);
        }

        // a reference inside an object or an array stays in the literal, the rules reject it
        if (text is null)
            return new LiteralSource(json);

        if (ResultTemplate.FindWholeReference(text) is { } number)
            return new CallResultSource(number);

        var numbers = ResultTemplate.FindReferences(text);
        return numbers.Count > 0 ? new TemplateSource(text, numbers) : new LiteralSource(json);
    }
}

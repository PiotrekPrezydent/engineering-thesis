using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

// "{{result:N}}" stands for the result of call N, as a whole value or inside a text
public static class ResultTemplate
{
    private static readonly Regex WholeReference = new(@"^\s*\{\{result:(\d+)\}\}\s*$");
    private static readonly Regex Reference = new(@"\{\{result:(\d+)\}\}");

    // the number of the call when the whole text is one reference
    public static int? FindWholeReference(string text)
    {
        var match = WholeReference.Match(text);
        return match.Success ? ToNumber(match) : null;
    }

    // numbers of all references in the text, each once, in the order of the text
    public static IReadOnlyList<int> FindReferences(string text)
    {
        return Reference.Matches(text).Select(ToNumber).Distinct().ToList();
    }

    public static bool ContainsReference(string text)
    {
        return Reference.IsMatch(text);
    }

    // text results go in without quotes, other results as json text
    public static string Fill(string text, Func<int, string> resultJson)
    {
        return Reference.Replace(text, match => AsText(resultJson(ToNumber(match))));
    }

    private static string AsText(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.String ? root.GetString()! : root.GetRawText();
    }

    // a number too big for int points to no call, so the rules reject it
    private static int ToNumber(Match match)
    {
        return int.TryParse(match.Groups[1].Value, out var number) ? number : int.MaxValue;
    }
}

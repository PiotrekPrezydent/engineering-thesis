using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

// "{{result:N}}" stands for the result of call N, as a whole value or inside a text
public static class ResultTemplate
{
    // characters of a text with the results in it, as much as one result can have
    public const int MaxFilledLength = 256 * 1024;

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

    // text results go in without quotes, other results as json text; null when the text would be too long, because a short
    // one can refer to the same big result many times
    public static string? Fill(string text, Func<int, string> resultJson)
    {
        var filled = new StringBuilder();
        var end = 0;

        foreach (Match match in Reference.Matches(text))
        {
            filled.Append(text, end, match.Index - end).Append(AsText(resultJson(ToNumber(match))));
            end = match.Index + match.Length;

            if (filled.Length > MaxFilledLength)
                return null;
        }

        filled.Append(text, end, text.Length - end);
        return filled.Length > MaxFilledLength ? null : filled.ToString();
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

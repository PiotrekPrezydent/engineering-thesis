using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members.Tools;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// tool names like BobsPhone_FileTools_SaveFile for one generation, unique ignoring letter case (BobsPhone2_...); two devices
// can have the same method, so the name of the member is always a part; a limit of the provider apis, not a business rule, so
// the names are built on the fly and never stored
internal static class ToolAliasBuilder
{
    // the common part of the gemini, openai and anthropic limits, without . : and - known to some of them only
    public const int MaxLength = 64;
    private static readonly Regex AllowedAlias = new("^[A-Za-z][A-Za-z0-9_]{0,63}$");

    public static IReadOnlyDictionary<ToolId, string> Build(GroupSnapshot group)
    {
        var aliases = new Dictionary<ToolId, string>();
        var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // members in the order of the snapshot, each of them once
        foreach (var member in group.Members.Where(m => m.Tools.Count > 0))
        {
            // one number for all tools of the member, so the model sees which tools are on one device
            var name = MemberPart(member.Name);
            var number = 1;
            while (!prefixes.Add(name + NumberText(number)))
                number++;

            // the same method from two plugins of one member gets a number after the method part
            var methodParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ordered = member.Tools
                .OrderBy(t => t.ToolId.MethodKey, StringComparer.Ordinal)
                .ThenBy(t => t.ToolId.InstallationId.Value);

            foreach (var tool in ordered)
            {
                var methodPart = Unique(MethodPart(tool.ToolId.MethodKey), methodParts);

                // a cut name can repeat another one, then a counter goes at the end
                var alias = Fit(name, number, methodPart, 1);
                for (var counter = 2; !taken.Add(alias); counter++)
                    alias = Fit(name, number, methodPart, counter);

                if (!AllowedAlias.IsMatch(alias))
                    throw new InvalidOperationException($"tool alias {alias} does not fit the provider limits");

                aliases[tool.ToolId] = alias;
            }
        }

        return aliases;
    }

    // "Bob's phone" -> "BobsPhone", empty or starting with a digit gets the prefix P
    private static string MemberPart(string name)
    {
        var part = JoinWords(name, keepUnderscore: false, capitalizeFirst: true);
        return part.Length == 0 || char.IsDigit(part[0]) ? "P" + part : part;
    }

    // Class.Method -> Class_Method; _ stays and the first letter keeps its case, so a valid name does not change
    private static string MethodPart(string methodKey)
    {
        var part = JoinWords(methodKey.Replace('.', '_'), keepUnderscore: true, capitalizeFirst: false);
        return part.Length == 0 ? "F" : part;
    }

    private static string JoinWords(string text, bool keepUnderscore, bool capitalizeFirst)
    {
        var builder = new StringBuilder();
        var startOfWord = capitalizeFirst;

        foreach (var c in WithoutDiacritics(text))
        {
            if (char.IsAsciiLetterOrDigit(c) || (keepUnderscore && c == '_'))
            {
                builder.Append(startOfWord ? char.ToUpperInvariant(c) : c);
                startOfWord = false;
            }
            else if (char.IsWhiteSpace(c) || ((char.IsPunctuation(c) || char.IsSymbol(c)) && c is not '\'' and not '’'))
            {
                startOfWord = capitalizeFirst || builder.Length > 0;
            }

            // apostrophes and letters outside ascii are dropped inside the word: "Bob's" -> "Bobs"
        }

        return builder.ToString();
    }

    // "Łukasz Żółć" -> "Lukasz Zolc"; ł does not decompose, so it is replaced by hand
    private static string WithoutDiacritics(string text)
    {
        var decomposed = text.Replace('ł', 'l').Replace('Ł', 'L').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString();
    }

    private static string Unique(string methodPart, HashSet<string> used)
    {
        var candidate = methodPart;
        for (var number = 2; !used.Add(candidate); number++)
            candidate = methodPart + number;

        return candidate;
    }

    // cuts the member part first (to one letter), then the method part, never the numbers
    private static string Fit(string name, int number, string methodPart, int counter)
    {
        var numberText = NumberText(number);
        var counterText = NumberText(counter);

        var room = MaxLength - 1 - numberText.Length - counterText.Length;
        var methodLength = Math.Min(methodPart.Length, room - 1);
        var nameLength = Math.Min(name.Length, room - methodLength);

        return name[..nameLength] + numberText + "_" + methodPart[..methodLength] + counterText;
    }

    private static string NumberText(int number)
    {
        return number > 1 ? number.ToString(CultureInfo.InvariantCulture) : "";
    }
}

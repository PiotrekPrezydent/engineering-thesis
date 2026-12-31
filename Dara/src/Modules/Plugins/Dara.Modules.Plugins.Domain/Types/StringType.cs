using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dara.Modules.Plugins.Domain.Types;

// text; char, guid, dates, uri and c# enums are text too
public sealed record StringType : TypeDescriptor
{
    // a pattern comes from the plugin author, so it never runs longer than this
    public static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(200);

    // uuid, date-time, date, time, uri, email; other formats are not checked
    public string? Format { get; init; }

    // the whole value must match, like [RegularExpression]
    public string? Pattern { get; init; }

    // lengths count unicode code points, like json schema
    public int? MinLength { get; init; }
    public int? MaxLength { get; init; }

    // allowed values, from a c# enum or [AllowedValues]
    public IReadOnlyList<string>? Enum { get; init; }

    // a type with allowed values fits when each of them is valid here, otherwise every constraint must be as strict;
    // patterns are compared literally because two regular expressions cannot be compared in general
    public override bool Accepts(TypeDescriptor other)
    {
        return other is StringType s
            && NullFits(other)
            && (s.Enum is not null
                ? s.Enum.All(v => TextProblems(v).Count == 0)
                : Enum is null
                  && (Format is null || Format == s.Format)
                  && (Pattern is null || Pattern == s.Pattern)
                  && (MinLength is not > 0 || s.MinLength >= MinLength)
                  && (MaxLength is null || s.MaxLength <= MaxLength));
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            problems.Add(Problem(path, "must be a string"));
            return;
        }

        if (!TryRead(value, out var text))
        {
            problems.Add(Problem(path, "must be valid unicode text"));
            return;
        }

        problems.AddRange(TextProblems(text).Select(p => Problem(path, p)));
    }

    // json may escape one half of a surrogate pair, which is no text
    private static bool TryRead(JsonElement value, out string text)
    {
        try
        {
            text = value.GetString()!;
            return true;
        }
        catch (InvalidOperationException)
        {
            text = "";
            return false;
        }
    }

    private List<string> TextProblems(string text)
    {
        var problems = new List<string>();
        var length = text.EnumerateRunes().Count();

        if (length < MinLength)
        {
            problems.Add($"must have at least {MinLength} characters");
        }

        if (length > MaxLength)
        {
            problems.Add($"must have at most {MaxLength} characters");
        }

        if (Enum is not null && !Enum.Contains(text))
        {
            problems.Add($"must be one of: {string.Join(", ", Enum)}");
        }

        if (Format is not null && !FitsFormat(Format, text))
        {
            problems.Add($"must be in format {Format}");
        }

        if (Pattern is not null && PatternProblem(Pattern, text) is { } problem)
        {
            problems.Add(problem);
        }

        return problems;
    }

    // the leftmost match must cover the whole text, the same check as [RegularExpression] in the plugin
    private static string? PatternProblem(string pattern, string text)
    {
        try
        {
            var match = Regex.Match(text, pattern, RegexOptions.None, PatternTimeout);
            return match.Success && match.Index == 0 && match.Length == text.Length
                ? null
                : $"must match pattern {pattern}";
        }
        catch (RegexMatchTimeoutException)
        {
            return $"took too long to check against pattern {pattern}";
        }
        catch (ArgumentException)
        {
            return $"cannot be checked, pattern {pattern} is not a valid regular expression";
        }
    }

    // formats are read the way system.text.json on the client reads them
    private static bool FitsFormat(string format, string text)
    {
        return format switch
        {
            "uuid" => Guid.TryParseExact(text, "D", out _),
            "date-time" => ReadsAsDateTime(text),
            "date" => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "time" => TimeOnly.TryParseExact(text, ["HH:mm:ss.FFFFFFF", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "uri" => Uri.TryCreate(text, UriKind.Absolute, out _),
            "email" => IsEmail(text),
            _ => true
        };
    }

    // a DateTime parameter takes values without an offset, like default(DateTime) that no offset east of utc fits
    private static bool ReadsAsDateTime(string text)
    {
        var reader = new Utf8JsonReader(JsonSerializer.SerializeToUtf8Bytes(text));
        return reader.Read() && (reader.TryGetDateTime(out _) || reader.TryGetDateTimeOffset(out _));
    }

    // one @ with text on both sides, like [EmailAddress]
    private static bool IsEmail(string text)
    {
        var at = text.IndexOf('@');
        return at > 0 && at != text.Length - 1 && at == text.LastIndexOf('@');
    }
}

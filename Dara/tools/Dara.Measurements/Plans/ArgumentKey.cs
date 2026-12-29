using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dara.Measurements.Plans;

// one of: Text (letter case and the characters around it do not matter), Number, Boolean, Time (2027-02-15T10:00 or days
// from the date in the instruction: +0, +1T08:00), Expression (without spaces), Result (the result of the given step of
// the key, Inside: also as a part of a text), Any, AnyOf (one of the given). Value: the number of that result when it is
// known beforehand, a text with this number has the same effect
public sealed partial record ArgumentKey(
    string? Text = null,
    decimal? Number = null,
    bool? Boolean = null,
    string? Time = null,
    string? Expression = null,
    int? Result = null,
    bool Inside = false,
    decimal? Value = null,
    bool Any = false,
    IReadOnlyList<ArgumentKey>? AnyOf = null)
{
    // numberOf: the number that a step of the key has in the checked plan, null when the plan does not have it
    public bool Accepts(JsonElement? value, DateOnly sentOn, Func<int, int?> numberOf, bool byEffect)
    {
        if (Any)
            return true;
        if (AnyOf is not null)
            return AnyOf.Any(k => k.Accepts(value, sentOn, numberOf, byEffect));
        if (value is not { } given)
            return false;

        var text = given.ValueKind == JsonValueKind.String ? given.GetString()! : given.GetRawText();
        if (Text is not null)
            return string.Equals(Trim(text), Trim(Text), StringComparison.OrdinalIgnoreCase);
        if (Number is not null)
            return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number == Number;
        if (Boolean is not null)
            return bool.TryParse(text, out var boolean) && boolean == Boolean;
        if (Time is not null)
            return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
                && time.DateTime == TimeFrom(Time, sentOn);
        if (Expression is not null)
            return string.Concat(text.Where(c => !char.IsWhiteSpace(c))) == Expression;
        if (byEffect && Value is not null && NumberInText().Matches(text).Any(m => decimal.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture) == Value))
            return true;
        if (Result is not null && numberOf(Result.Value) is { } step)
            return Inside ? text.Contains($"{{{{result:{step}}}}}", StringComparison.Ordinal) : text.Trim() == $"{{{{result:{step}}}}}";

        return false;
    }

    private static DateTime TimeFrom(string time, DateOnly sentOn)
    {
        if (!time.StartsWith('+'))
            return DateTime.Parse(time, CultureInfo.InvariantCulture);

        var parts = time.Split('T');
        var hour = parts.Length == 1 ? TimeOnly.MinValue : TimeOnly.Parse(parts[1], CultureInfo.InvariantCulture);
        return sentOn.AddDays(int.Parse(parts[0], CultureInfo.InvariantCulture)).ToDateTime(hour);
    }

    private static string Trim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && !char.IsLetterOrDigit(text[start]))
            start++;
        while (end > start && !char.IsLetterOrDigit(text[end - 1]))
            end--;
        return text[start..end];
    }

    [GeneratedRegex(@"\d+([.,]\d+)?")]
    private static partial Regex NumberInText();
}

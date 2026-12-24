using System.Globalization;
using System.Text.Json;

namespace Dara.Measurements.Plans;

// one of: Text (letter case and the characters around it do not matter), Number, Boolean, Time, Expression (without
// spaces), Result (the result of the given step of the key, Inside: also as a part of a text), Any
public sealed record ArgumentKey(
    string? Text = null,
    decimal? Number = null,
    bool? Boolean = null,
    string? Time = null,
    string? Expression = null,
    int? Result = null,
    bool Inside = false,
    bool Any = false)
{
    // numberOf: the number that a step of the key has in the checked plan, null when the plan does not have it
    public bool Accepts(JsonElement? value, Func<int, int?> numberOf)
    {
        if (Any)
            return true;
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
                && time.DateTime == DateTime.Parse(Time, CultureInfo.InvariantCulture);
        if (Expression is not null)
            return string.Concat(text.Where(c => !char.IsWhiteSpace(c))) == Expression;
        if (Result is not null && numberOf(Result.Value) is { } step)
            return Inside ? text.Contains($"{{{{result:{step}}}}}", StringComparison.Ordinal) : text.Trim() == $"{{{{result:{step}}}}}";

        return false;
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
}

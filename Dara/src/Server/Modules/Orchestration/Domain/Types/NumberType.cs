using System.Globalization;
using System.Text.Json;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// any number; float, double and decimal
public sealed record NumberType : TypeDescription
{
    public decimal? Minimum { get; init; }
    public decimal? Maximum { get; init; }

    // an integer fits a number when its range fits
    public override bool Accepts(TypeDescription other)
    {
        return other switch
        {
            NumberType n => NullFits(other) && InRange(n.Minimum, n.Maximum),
            IntegerType i => NullFits(other) && InRange(i.Minimum, i.Maximum),
            _ => false
        };
    }

    private protected override void CollectValue(JsonElement value, string path, List<string> problems)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var approximate))
        {
            problems.Add(Problem(path, "must be a number"));
            return;
        }

        // decimal keeps bounds like 0.1 exact, double covers values out of the decimal range
        var exact = value.TryGetDecimal(out var number);

        if (Minimum is { } minimum && (exact ? number < minimum : approximate < (double)minimum))
        {
            problems.Add(Problem(path, string.Create(CultureInfo.InvariantCulture, $"must be at least {minimum}")));
        }

        if (Maximum is { } maximum && (exact ? number > maximum : approximate > (double)maximum))
        {
            problems.Add(Problem(path, string.Create(CultureInfo.InvariantCulture, $"must be at most {maximum}")));
        }
    }

    private bool InRange(decimal? minimum, decimal? maximum)
    {
        return (Minimum is null || minimum >= Minimum) && (Maximum is null || maximum <= Maximum);
    }
}

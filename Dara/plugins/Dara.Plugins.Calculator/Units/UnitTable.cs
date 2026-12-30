using Dara.Plugins.Calculator.Values;

namespace Dara.Plugins.Calculator.Units;

// every unit with its kind and its factor to the base unit of the kind (meter, gram, liter, second, byte); temperatures
// go through kelvin by their formulas; US gallon and cup, data units of 1024
internal static class UnitTable
{
    private const double AbsoluteZeroCelsius = 273.15;

    private static readonly Dictionary<Unit, (Kind Kind, double Factor)> Units = new()
    {
        [Unit.Millimeter] = (Kind.Length, 0.001),
        [Unit.Centimeter] = (Kind.Length, 0.01),
        [Unit.Meter] = (Kind.Length, 1),
        [Unit.Kilometer] = (Kind.Length, 1000),
        [Unit.Inch] = (Kind.Length, 0.0254),
        [Unit.Foot] = (Kind.Length, 0.3048),
        [Unit.Yard] = (Kind.Length, 0.9144),
        [Unit.Mile] = (Kind.Length, 1609.344),
        [Unit.Gram] = (Kind.Mass, 1),
        [Unit.Kilogram] = (Kind.Mass, 1000),
        [Unit.Pound] = (Kind.Mass, 453.59237),
        [Unit.Ounce] = (Kind.Mass, 28.349523125),
        [Unit.Milliliter] = (Kind.Volume, 0.001),
        [Unit.Liter] = (Kind.Volume, 1),
        [Unit.Gallon] = (Kind.Volume, 3.785411784),
        [Unit.Cup] = (Kind.Volume, 0.2365882365),
        [Unit.Celsius] = (Kind.Temperature, 1),
        [Unit.Fahrenheit] = (Kind.Temperature, 1),
        [Unit.Kelvin] = (Kind.Temperature, 1),
        [Unit.Second] = (Kind.Time, 1),
        [Unit.Minute] = (Kind.Time, 60),
        [Unit.Hour] = (Kind.Time, 3600),
        [Unit.Day] = (Kind.Time, 86400),
        [Unit.Byte] = (Kind.Data, 1),
        [Unit.Kilobyte] = (Kind.Data, 1024),
        [Unit.Megabyte] = (Kind.Data, 1024 * 1024),
        [Unit.Gigabyte] = (Kind.Data, 1024 * 1024 * 1024),
    };

    private enum Kind
    {
        Length,
        Mass,
        Volume,
        Temperature,
        Time,
        Data,
    }

    public static double Convert(double value, Unit from, Unit to)
    {
        var source = Find(from);
        var target = Find(to);
        if (source.Kind != target.Kind)
            throw new ArgumentException($"{from} is a unit of {Name(source.Kind)} and {to} of {Name(target.Kind)}", nameof(to));

        return source.Kind == Kind.Temperature ? FromKelvin(ToKelvin(value, from), to) : value * source.Factor / target.Factor;
    }

    private static (Kind Kind, double Factor) Find(Unit unit)
    {
        return Units.TryGetValue(unit, out var found) ? found : throw new ArgumentException($"{unit} is not a unit", nameof(unit));
    }

    private static string Name(Kind kind)
    {
        return kind.ToString().ToLowerInvariant();
    }

    private static double ToKelvin(double value, Unit from)
    {
        var kelvin = from switch
        {
            Unit.Celsius => value + AbsoluteZeroCelsius,
            Unit.Fahrenheit => (value - 32) * 5 / 9 + AbsoluteZeroCelsius,
            _ => value,
        };
        if (kelvin < 0)
            throw new ArgumentOutOfRangeException(nameof(value), $"{value} {from} is below absolute zero");

        return kelvin;
    }

    private static double FromKelvin(double kelvin, Unit to)
    {
        return to switch
        {
            Unit.Celsius => kelvin - AbsoluteZeroCelsius,
            Unit.Fahrenheit => (kelvin - AbsoluteZeroCelsius) * 9 / 5 + 32,
            _ => kelvin,
        };
    }
}

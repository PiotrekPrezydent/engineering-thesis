using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Dara.Plugins.Calculator.Expressions;
using Dara.Plugins.Calculator.Units;
using Dara.Plugins.Calculator.Values;

namespace Dara.Plugins.Calculator.Functions;

// sample plugin: arithmetic on floating point numbers and unit conversion, so the model does not count in its head. Expressions are read by
// a parser of the plugin, never evaluated or compiled; the number of decimals is a preference, the longest expression a
// hidden limit fixed by the installation
public class Calculator
{
    public double Evaluate(
        [StringLength(500, MinimumLength = 1)] string expression,
        [Range(0, 15)] int decimals = 4,
        int maxExpressionLength = 200)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExpressionLength, 1);
        if (expression.Length > maxExpressionLength)
            throw new ArgumentException($"the expression is longer than {maxExpressionLength} characters", nameof(expression));

        var result = Rounded(ExpressionParser.Evaluate(expression), decimals);
        Console.WriteLine($"{expression} = {result.ToString(CultureInfo.InvariantCulture)}");
        return result;
    }

    public double ConvertUnit(double value, Unit from, Unit to, [Range(0, 15)] int decimals = 4)
    {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), "the value must be a finite number");

        var result = Rounded(UnitTable.Convert(value, from, to), decimals);
        Console.WriteLine($"{value.ToString(CultureInfo.InvariantCulture)} {from} = {result.ToString(CultureInfo.InvariantCulture)} {to}");
        return result;
    }

    // half away from zero, and never a negative zero
    private static double Rounded(double value, int decimals)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, 15);
        if (!double.IsFinite(value))
            throw new OverflowException("the result is outside the range of numbers");

        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }
}

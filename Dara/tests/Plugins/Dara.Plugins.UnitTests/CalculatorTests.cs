namespace Dara.Plugins.UnitTests;

public class CalculatorTests
{
    private readonly Calculator.Functions.Calculator _calculator = new();

    [Theory]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("10 - 4 - 3", 3)]
    [InlineData("8 / 4 / 2", 1)]
    [InlineData("-2^2", -4)]
    [InlineData("2^3^2", 512)]
    [InlineData("1 / 3", 0.3333)]
    public void ExpressionHasTheOrderOfMathematics(string expression, double expected)
    {
        Assert.Equal(expected, _calculator.Evaluate(expression));
    }

    // the model must not tell an infinity or half of an expression as the result
    [Theory]
    [InlineData("1 / 0")]
    [InlineData("2 +")]
    [InlineData("(2")]
    [InlineData("2 3")]
    [InlineData("System.IO")]
    public void ExpressionWithoutAResultIsRefused(string expression)
    {
        Assert.ThrowsAny<Exception>(() => _calculator.Evaluate(expression));
    }
}

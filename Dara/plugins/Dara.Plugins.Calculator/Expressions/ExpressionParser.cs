using System.Globalization;

namespace Dara.Plugins.Calculator.Expressions;

// a recursive descent parser that computes while it reads, on double in the invariant culture; nothing is compiled or run.
// Grammar, loosest first: sum (+ -), product (* / %), sign (unary + -), power (^, right to left), then a number, a
// constant (pi, e), a function of one argument (sqrt, abs, round, sin, cos, tan in radians, log of base 10, ln) or a
// bracket. Every step that gives no number or an infinite one is an error, and so is nesting deeper than the limit
internal sealed class ExpressionParser
{
    private const int MaxDepth = 50;

    private static readonly Dictionary<string, Func<double, double>> Functions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = Math.Sqrt,
        ["abs"] = Math.Abs,
        ["round"] = value => Math.Round(value, MidpointRounding.AwayFromZero),
        ["sin"] = Math.Sin,
        ["cos"] = Math.Cos,
        ["tan"] = Math.Tan,
        ["log"] = Math.Log10,
        ["ln"] = Math.Log,
    };

    private static readonly Dictionary<string, double> Constants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pi"] = Math.PI,
        ["e"] = Math.E,
    };

    private readonly string _text;
    private int _position;
    private int _depth;

    private ExpressionParser(string text)
    {
        _text = text;
    }

    public static double Evaluate(string expression)
    {
        var parser = new ExpressionParser(expression);
        var value = parser.Sum();
        parser.SkipSpaces();
        if (parser._position < expression.Length)
            throw parser.Unexpected();

        return value;
    }

    private double Sum()
    {
        var value = Product();
        while (true)
        {
            if (Take('+'))
                value = Checked(value + Product(), "the sum");
            else if (Take('-'))
                value = Checked(value - Product(), "the difference");
            else
                return value;
        }
    }

    private double Product()
    {
        var value = Sign();
        while (true)
        {
            if (Take('*'))
            {
                value = Checked(value * Sign(), "the product");
            }
            else if (Take('/'))
            {
                var divisor = Sign();
                value = Checked(value / NotZero(divisor), "the quotient");
            }
            else if (Take('%'))
            {
                var divisor = Sign();
                value = Checked(value % NotZero(divisor), "the remainder");
            }
            else
            {
                return value;
            }
        }
    }

    // a sign binds looser than a power: -2^2 is -4
    private double Sign()
    {
        if (Take('+'))
            return Nested(Sign);

        if (Take('-'))
            return -Nested(Sign);

        return Power();
    }

    private double Power()
    {
        var value = Primary();
        if (!Take('^'))
            return value;

        return Checked(Math.Pow(value, Nested(Sign)), "the power");
    }

    private double Primary()
    {
        SkipSpaces();
        if (_position >= _text.Length)
            throw new ArgumentException("the expression ends too early", "expression");

        var c = _text[_position];
        if (char.IsAsciiDigit(c) || c == '.')
            return Number();

        if (c == '(')
        {
            _position++;
            var value = Nested(Sum);
            Expect(')');
            return value;
        }

        if (char.IsAsciiLetter(c))
            return Name();

        throw Unexpected();
    }

    private double Number()
    {
        var start = _position;
        while (_position < _text.Length && (char.IsAsciiDigit(_text[_position]) || _text[_position] == '.'))
            _position++;

        // an exponent only when digits follow, so 2e is 2 followed by the constant e
        if (_position < _text.Length && _text[_position] is 'e' or 'E')
        {
            var exponent = _position + 1;
            if (exponent < _text.Length && _text[exponent] is '+' or '-')
                exponent++;

            if (exponent < _text.Length && char.IsAsciiDigit(_text[exponent]))
            {
                _position = exponent;
                while (_position < _text.Length && char.IsAsciiDigit(_text[_position]))
                    _position++;
            }
        }

        var text = _text[start.._position];
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var value))
            throw new ArgumentException($"{text} is not a number", "expression");

        return Checked(value, text);
    }

    private double Name()
    {
        var start = _position;
        while (_position < _text.Length && char.IsAsciiLetter(_text[_position]))
            _position++;

        var name = _text[start.._position];
        if (Functions.TryGetValue(name, out var function))
        {
            Expect('(');
            var argument = Nested(Sum);
            Expect(')');
            return Checked(function(argument), $"{name.ToLowerInvariant()}({argument.ToString(CultureInfo.InvariantCulture)})");
        }

        if (Constants.TryGetValue(name, out var constant))
            return constant;

        throw new ArgumentException($"{name} is not a function or a constant", "expression");
    }

    private double Nested(Func<double> read)
    {
        if (++_depth > MaxDepth)
            throw new ArgumentException($"the expression is nested deeper than {MaxDepth} levels", "expression");

        var value = read();
        _depth--;
        return value;
    }

    private bool Take(char expected)
    {
        SkipSpaces();
        if (_position >= _text.Length || _text[_position] != expected)
            return false;

        _position++;
        return true;
    }

    private void Expect(char expected)
    {
        if (!Take(expected))
            throw _position >= _text.Length
                ? new ArgumentException($"the expression ends before {expected}", "expression")
                : Unexpected();
    }

    private void SkipSpaces()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
            _position++;
    }

    private ArgumentException Unexpected()
    {
        return new ArgumentException($"unexpected {_text[_position]} at character {_position + 1}", "expression");
    }

    private static double NotZero(double divisor)
    {
        return divisor == 0 ? throw new DivideByZeroException("division by zero") : divisor;
    }

    private static double Checked(double value, string what)
    {
        if (double.IsNaN(value))
            throw new ArithmeticException($"{what} has no value");

        if (double.IsInfinity(value))
            throw new OverflowException($"{what} is outside the range of numbers");

        return value;
    }
}

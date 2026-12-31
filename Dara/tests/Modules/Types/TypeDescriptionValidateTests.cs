using System.Diagnostics;
using System.Text.Json;

namespace Dara.Modules.UnitTests.Types;

// built into the unit tests of every module that has its own copy of the types, so no copy may behave differently
public class TypeDescriptionValidateTests
{
    private static readonly StringType Text = new();
    private static readonly IntegerType Integer = new();

    [Fact]
    public void NullFitsOnlyNullableType()
    {
        Assert.Equal(["cannot be null"], Integer.Validate("null"));
        Assert.Empty((Integer with { IsNullable = true }).Validate("null"));
    }

    [Fact]
    public void TextThatIsNotJsonIsOneProblem()
    {
        Assert.Equal(["is not valid json"], Text.Validate("not json"));
        Assert.Equal(["is not valid json"], Integer.Validate("{"));
    }

    // json takes the escape of one half of a surrogate pair, no text has it
    [Theory]
    [InlineData(@"\ud800")]
    [InlineData(@"a\udc00b")]
    public void HalfOfASurrogatePairIsAProblem(string escaped)
    {
        Assert.Equal(["must be valid unicode text"], Text.Validate($"\"{escaped}\""));
        Assert.Empty(Text.Validate(@"""\ud83d\ude00"""));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void StringMustBeString(string json)
    {
        Assert.Equal(["must be a string"], Text.Validate(json));
    }

    [Fact]
    public void LengthCountsCodePoints()
    {
        var one = Text with { MinLength = 1, MaxLength = 1 };

        Assert.Empty(one.Validate("\"😀\""));
        Assert.Equal(["must have at least 1 characters"], one.Validate("\"\""));
        Assert.Equal(["must have at most 1 characters"], one.Validate("\"ab\""));
    }

    [Fact]
    public void EnumAllowsOnlyItsValues()
    {
        var colors = Text with { Enum = ["Red", "Green"] };

        Assert.Empty(colors.Validate("\"Red\""));
        Assert.Equal(["must be one of: Red, Green"], colors.Validate("\"red\""));
    }

    [Theory]
    [InlineData("uuid", "3f2504e0-4f89-11d3-9a0c-0305e82c3301", true)]
    [InlineData("uuid", "3f2504e04f8911d39a0c0305e82c3301", false)]
    [InlineData("date-time", "2026-11-30T10:15:00Z", true)]
    [InlineData("date-time", "2026-11-30T10:15:00.123+01:00", true)]
    [InlineData("date-time", "30.11.2026 10:15", false)]
    [InlineData("date", "2026-11-30", true)]
    [InlineData("date", "2026-11-30T10:15:00", false)]
    [InlineData("time", "10:15:30", true)]
    [InlineData("time", "10:15:30.5", true)]
    [InlineData("time", "10:15", true)]
    [InlineData("time", "25:00", false)]
    [InlineData("uri", "https://example.com/a?b=c", true)]
    [InlineData("uri", "/relative/path", false)]
    [InlineData("email", "someone@example.com", true)]
    [InlineData("email", "someone@", false)]
    [InlineData("email", "@example.com", false)]
    [InlineData("email", "a@b@c", false)]
    [InlineData("color", "anything", true)]
    public void FormatIsChecked(string format, string text, bool valid)
    {
        var problems = (Text with { Format = format }).Validate(JsonSerializer.Serialize(text));

        Assert.Equal(valid ? [] : [$"must be in format {format}"], problems);
    }

    [Fact]
    public void PatternMustMatchWholeValue()
    {
        var letters = Text with { Pattern = "[a-z]+" };

        Assert.Empty(letters.Validate("\"abc\""));
        Assert.Equal(["must match pattern [a-z]+"], letters.Validate("\"abc1\""));
    }

    [Fact]
    public void BrokenPatternIsProblemNotException()
    {
        var problems = (Text with { Pattern = "[a-" }).Validate("\"a\"");

        Assert.Contains("not a valid regular expression", Assert.Single(problems));
    }

    [Fact]
    public void SlowPatternStopsAtTimeLimit()
    {
        var slow = Text with { Pattern = "(a|aa)+$" };
        var value = JsonSerializer.Serialize(new string('a', 5000) + "!");

        var watch = Stopwatch.StartNew();
        var problems = slow.Validate(value);

        Assert.Contains("took too long", Assert.Single(problems));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void AllStringProblemsAreListed()
    {
        var code = Text with { MaxLength = 2, Pattern = "[0-9]+", Enum = ["12"] };

        Assert.Equal(3, code.Validate("\"abc\"").Count);
    }

    [Theory]
    [InlineData("5.0")]
    [InlineData("1.5")]
    [InlineData("\"5\"")]
    [InlineData("99999999999999999999")]
    public void IntegerMustBeWholeNumberThatFitsLong(string json)
    {
        Assert.Equal(["must be an integer"], Integer.Validate(json));
    }

    [Fact]
    public void IntegerRangeIsChecked()
    {
        var count = Integer with { Minimum = 1, Maximum = 10 };

        Assert.Empty(count.Validate("1"));
        Assert.Empty(count.Validate("10"));
        Assert.Equal(["must be at least 1"], count.Validate("0"));
        Assert.Equal(["must be at most 10"], count.Validate("11"));
    }

    [Fact]
    public void NumberAcceptsIntegersAndFractions()
    {
        var number = new NumberType();

        Assert.Empty(number.Validate("3"));
        Assert.Empty(number.Validate("-2.75"));
        Assert.Empty(number.Validate("1e300"));
        Assert.Equal(["must be a number"], number.Validate("\"3\""));
    }

    [Fact]
    public void NumberRangeIsExactForDecimalsAndWorksBeyondThem()
    {
        var level = new NumberType { Minimum = 0.1m, Maximum = 0.3m };

        Assert.Empty(level.Validate("0.1"));
        Assert.Empty(level.Validate("0.3"));
        Assert.Equal(["must be at least 0.1"], level.Validate("0.09"));
        Assert.Equal(["must be at most 0.3"], level.Validate("0.30001"));
        Assert.Equal(["must be at most 0.3"], level.Validate("1e40"));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", true)]
    [InlineData("\"true\"", false)]
    [InlineData("1", false)]
    public void BooleanIsTrueOrFalse(string json, bool valid)
    {
        Assert.Equal(valid, new BooleanType().Validate(json).Count == 0);
    }

    [Theory]
    [InlineData("[]", "must have at least 1 items")]
    [InlineData("[1]", null)]
    [InlineData("[1, 2]", null)]
    [InlineData("[1, 2, 3]", "must have at most 2 items")]
    public void ArrayHasFromTheLeastToTheMostItems(string json, string? problem)
    {
        var numbers = new ArrayType(Integer) { MinItems = 1, MaxItems = 2 };

        Assert.Equal(problem is null ? [] : [problem], numbers.Validate(json));
    }

    [Fact]
    public void ProblemOfAnArrayItemHasItsIndex()
    {
        var numbers = new ArrayType(Integer with { Minimum = 0 });

        Assert.Equal(["must be an array"], numbers.Validate("1"));
        Assert.Equal(["[1]: must be at least 0"], numbers.Validate("[1, -1]"));
        Assert.Equal(["[1]: must be an integer"], numbers.Validate("[1, \"x\"]"));
    }

    [Fact]
    public void ObjectChecksPropertiesWithTheirPath()
    {
        var address = new ObjectType([new("street", Text, true), new("zip", Text with { MaxLength = 6 }, false)]);
        var person = new ObjectType([new("name", Text, true), new("home", address, true)]);

        Assert.Empty(person.Validate("""{"name":"Ann","home":{"street":"Long"}}"""));
        Assert.Equal(["must be an object"], person.Validate("[]"));
        Assert.Equal(["home: is required"], person.Validate("""{"name":"Ann"}"""));
        Assert.Equal(
            ["home.street: is required", "home.zip: must have at most 6 characters"],
            person.Validate("""{"name":"Ann","home":{"zip":"1234567"}}"""));
        Assert.Equal(["name: cannot be null"], person.Validate("""{"name":null,"home":{"street":"Long"}}"""));
    }

    [Fact]
    public void KeysWithoutPropertyAreNotCheckedWithoutAdditionalProperties()
    {
        var address = new ObjectType([new("street", Text, true)]);

        Assert.Empty(address.Validate("""{"street":"Long","extra":[1, 2]}"""));
    }

    [Fact]
    public void DictionaryChecksValueUnderEveryKey()
    {
        var counts = new ObjectType([]) { AdditionalProperties = Integer };
        var nested = new ArrayType(counts);

        Assert.Empty(counts.Validate("""{"a":1,"b":2}"""));
        Assert.Equal(["b: must be an integer"], counts.Validate("""{"a":1,"b":"x"}"""));
        Assert.Equal(["[0].b: must be an integer"], nested.Validate("""[{"a":1,"b":"x"}]"""));
    }
}

namespace Dara.Modules.UnitTests.Types;

// built into the unit tests of every module that has its own copy of the types, so no copy may behave differently
public class TypeDescriptionAcceptsTests
{
    private static readonly StringType Text = new();
    private static readonly IntegerType Integer = new();

    public static TheoryData<TypeDescriptor> Samples =>
    [
        new StringType { Format = "uuid", IsNullable = true },
        new StringType { Pattern = "^[a-z]+$", MinLength = 1, MaxLength = 5 },
        new StringType { Enum = ["Red", "Green"] },
        new IntegerType { Minimum = 1, Maximum = 10 },
        new NumberType { Minimum = 0.5m },
        new BooleanType(),
        new ArrayType(Integer) { MinItems = 1, MaxItems = 3 },
        new ObjectType([new("street", Text, true), new("zip", Text with { IsNullable = true }, false)]),
        new ObjectType([]) { AdditionalProperties = Integer }
    ];

    [Theory]
    [MemberData(nameof(Samples))]
    public void TypeAcceptsItself(TypeDescriptor type)
    {
        Assert.True(type.Accepts(type));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void NullableAcceptsNonNullableButNotTheOtherWay(TypeDescriptor type)
    {
        var nullable = type with { IsNullable = true };
        var never = type with { IsNullable = false };

        Assert.True(nullable.Accepts(never));
        Assert.False(never.Accepts(nullable));
    }

    [Fact]
    public void DifferentJsonTypesDoNotFit()
    {
        Assert.False(Text.Accepts(Integer));
        Assert.False(Integer.Accepts(Text));
        Assert.False(new BooleanType().Accepts(Text));
        Assert.False(new ArrayType(Integer).Accepts(Integer));
        Assert.False(new ObjectType([]).Accepts(new ArrayType(Integer)));
    }

    [Fact]
    public void BoundedVariableFitsWiderParameter()
    {
        var parameter = new IntegerType { Minimum = 0, Maximum = 10 };

        Assert.True(parameter.Accepts(new IntegerType { Minimum = 1, Maximum = 5 }));
        Assert.False(parameter.Accepts(new IntegerType { Minimum = 1, Maximum = 11 }));
        Assert.False(parameter.Accepts(new IntegerType { Minimum = -1, Maximum = 5 }));
        Assert.False(parameter.Accepts(Integer));
        Assert.True(Integer.Accepts(parameter));
    }

    [Fact]
    public void NumberAcceptsIntegerInRangeButIntegerDoesNotAcceptNumber()
    {
        var number = new NumberType { Minimum = 0, Maximum = 100 };

        Assert.True(number.Accepts(new IntegerType { Minimum = 0, Maximum = 10 }));
        Assert.False(number.Accepts(Integer));
        Assert.True(new NumberType().Accepts(Integer));
        Assert.False(Integer.Accepts(new NumberType()));
    }

    [Fact]
    public void NumberRangeMustFit()
    {
        var parameter = new NumberType { Minimum = 0.5m, Maximum = 2.5m };

        Assert.True(parameter.Accepts(new NumberType { Minimum = 1m, Maximum = 2m }));
        Assert.True(parameter.Accepts(new NumberType { Minimum = 0.5m, Maximum = 2.5m }));
        Assert.False(parameter.Accepts(new NumberType { Minimum = 0.4m, Maximum = 2.5m }));
        Assert.False(parameter.Accepts(new NumberType { Minimum = 0.5m, Maximum = 2.6m }));
        Assert.False(parameter.Accepts(new NumberType()));
    }

    [Fact]
    public void FormatAndPatternAreComparedLiterally()
    {
        var uuid = Text with { Format = "uuid" };
        var letters = Text with { Pattern = "^[a-z]+$" };

        Assert.True(uuid.Accepts(uuid with { }));
        Assert.False(uuid.Accepts(Text));
        Assert.False(uuid.Accepts(Text with { Format = "date" }));
        Assert.True(Text.Accepts(uuid));

        Assert.True(letters.Accepts(Text with { Pattern = "^[a-z]+$" }));
        Assert.False(letters.Accepts(Text with { Pattern = "[a-z]+" }));
        Assert.False(letters.Accepts(Text));
    }

    [Fact]
    public void LengthsMustBeAsStrict()
    {
        var parameter = Text with { MinLength = 2, MaxLength = 10 };

        Assert.True(parameter.Accepts(Text with { MinLength = 3, MaxLength = 5 }));
        Assert.False(parameter.Accepts(Text with { MinLength = 1, MaxLength = 5 }));
        Assert.False(parameter.Accepts(Text with { MinLength = 3 }));
        Assert.True((Text with { MinLength = 0 }).Accepts(Text));
    }

    [Fact]
    public void EnumParameterAcceptsOnlySubsetOfValues()
    {
        var colors = Text with { Enum = ["Red", "Green", "Blue"] };

        Assert.True(colors.Accepts(Text with { Enum = ["Red", "Blue"] }));
        Assert.False(colors.Accepts(Text with { Enum = ["Red", "Pink"] }));
        Assert.False(colors.Accepts(Text));
    }

    [Fact]
    public void EnumValuesAreCheckedAgainstOtherConstraints()
    {
        var shortLetters = Text with { Pattern = "^[a-z]+$", MaxLength = 3 };

        Assert.True(shortLetters.Accepts(Text with { Enum = ["ab", "cde"] }));
        Assert.False(shortLetters.Accepts(Text with { Enum = ["ab", "cdef"] }));
        Assert.False(shortLetters.Accepts(Text with { Enum = ["ab", "C"] }));
        Assert.True((Text with { Format = "uuid" }).Accepts(Text with { Enum = ["3f2504e0-4f89-11d3-9a0c-0305e82c3301"] }));
    }

    [Fact]
    public void ArrayComparesItemsAndCounts()
    {
        var parameter = new ArrayType(new IntegerType { Minimum = 0 }) { MaxItems = 5 };

        Assert.True(parameter.Accepts(new ArrayType(new IntegerType { Minimum = 1 }) { MaxItems = 3 }));
        Assert.False(parameter.Accepts(new ArrayType(Integer) { MaxItems = 3 }));
        Assert.False(parameter.Accepts(new ArrayType(new IntegerType { Minimum = 1 })));
        Assert.False(new ArrayType(Integer) { MinItems = 1 }.Accepts(new ArrayType(Integer)));
    }

    [Fact]
    public void RequiredPropertyMustBeRequiredThere()
    {
        var parameter = new ObjectType([new("street", Text, true), new("zip", Text, false)]);

        Assert.True(parameter.Accepts(new ObjectType([new("street", Text, true)])));
        Assert.True(parameter.Accepts(new ObjectType([new("street", Text, true), new("zip", Text, true)])));
        Assert.False(parameter.Accepts(new ObjectType([new("street", Text, false)])));
        Assert.False(parameter.Accepts(new ObjectType([new("zip", Text, true)])));
    }

    [Fact]
    public void PropertyTypesMustFit()
    {
        var parameter = new ObjectType([new("count", new IntegerType { Minimum = 0 }, true)]);

        Assert.True(parameter.Accepts(new ObjectType([new("count", new IntegerType { Minimum = 1 }, true)])));
        Assert.False(parameter.Accepts(new ObjectType([new("count", Integer, true)])));
        Assert.False(parameter.Accepts(new ObjectType([new("count", Text, true)])));
    }

    [Fact]
    public void ExtraPropertiesFitWhenThereAreNoAdditionalPropertiesHere()
    {
        var parameter = new ObjectType([new("street", Text, true)]);

        Assert.True(parameter.Accepts(new ObjectType([new("street", Text, true), new("city", Text, true)])));
    }

    [Fact]
    public void DictionaryChecksValuesUnderEveryKey()
    {
        var counts = new ObjectType([]) { AdditionalProperties = new IntegerType { Minimum = 0 } };

        Assert.True(counts.Accepts(new ObjectType([]) { AdditionalProperties = new IntegerType { Minimum = 1 } }));
        Assert.False(counts.Accepts(new ObjectType([]) { AdditionalProperties = Text }));
        Assert.True(counts.Accepts(new ObjectType([new("a", new IntegerType { Minimum = 2 }, true)])));
        Assert.False(counts.Accepts(new ObjectType([new("a", Text, true)])));
    }

    [Fact]
    public void OptionalPropertyMustFitDictionaryValuesThere()
    {
        var parameter = new ObjectType([new("count", Integer, false)]);

        Assert.True(parameter.Accepts(new ObjectType([]) { AdditionalProperties = new IntegerType { Minimum = 1 } }));
        Assert.False(parameter.Accepts(new ObjectType([]) { AdditionalProperties = Text }));
    }
}

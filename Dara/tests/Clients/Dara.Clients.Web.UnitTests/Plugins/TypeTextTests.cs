using Dara.Clients.Web.Components.Plugins;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.UnitTests.Plugins;

// the text of a field as the json value of its type
public class TypeTextTests
{
    [Theory]
    [InlineData(TypeKind.String, "12", "\"12\"")]
    [InlineData(TypeKind.Integer, " 12 ", "12")]
    [InlineData(TypeKind.Number, "1.5", "1.5")]
    [InlineData(TypeKind.Boolean, "True", "true")]
    [InlineData(TypeKind.Array, "[1, 2]", "[1, 2]")]
    [InlineData(TypeKind.Object, "{\"a\": 1}", "{\"a\": 1}")]
    public void TextOfTheTypeIsItsJson(TypeKind kind, string text, string json)
    {
        Assert.Null(TypeText.TryToJson(text, new TypeDescription(kind), out var written));

        Assert.Equal(json, written);
    }

    [Theory]
    [InlineData(TypeKind.Integer, "1.5")]
    [InlineData(TypeKind.Integer, "")]
    [InlineData(TypeKind.Number, "twelve")]
    [InlineData(TypeKind.Boolean, "1")]
    [InlineData(TypeKind.Array, "{}")]
    [InlineData(TypeKind.Object, "{")]
    public void TextOfAnotherTypeIsRefused(TypeKind kind, string text)
    {
        Assert.NotNull(TypeText.TryToJson(text, new TypeDescription(kind), out _));
    }

    [Fact]
    public void EmptyTextIsNullOnlyWhereNullIsAllowed()
    {
        Assert.Null(TypeText.TryToJson("", new TypeDescription(TypeKind.Integer, Nullable: true), out var ofNumber));
        Assert.Null(TypeText.TryToJson("", new TypeDescription(TypeKind.String), out var ofText));

        Assert.Equal("null", ofNumber);
        Assert.Equal("\"\"", ofText);
    }
}

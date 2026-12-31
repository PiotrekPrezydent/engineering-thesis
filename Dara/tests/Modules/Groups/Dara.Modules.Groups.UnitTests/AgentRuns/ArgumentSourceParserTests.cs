using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

public class ArgumentSourceParserTests
{
    [Theory]
    [InlineData("\"/notes/a.txt\"")]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[\"a\",\"b\"]")]
    [InlineData("{\"zip\":\"00-001\"}")]
    [InlineData("\"costs {{result}} or {{result:x}}\"")]
    [InlineData("\"\\ud800 {{result:1}}\"")]
    public void ValueWithoutReferencesIsALiteral(string json)
    {
        Assert.Equal(new LiteralSource(json), ArgumentSourceParser.Parse(json));
    }

    [Theory]
    [InlineData("\"{{result:2}}\"", 2)]
    [InlineData("\"  {{result:1}} \"", 1)]
    [InlineData("\"{{result:0}}\"", 0)]
    [InlineData("\"{{result:99999999999}}\"", int.MaxValue)]
    public void WholeReferenceIsTheResultOfACall(string json, int number)
    {
        var source = Assert.IsType<CallResultSource>(ArgumentSourceParser.Parse(json));

        Assert.Equal(number, source.CallNumber);
        Assert.Equal([number], source.CallNumbers);
    }

    [Fact]
    public void ReferencesInsideATextMakeATemplate()
    {
        var source = Assert.IsType<TemplateSource>(
            ArgumentSourceParser.Parse("\"battery {{result:2}}%, files {{result:1}}, again {{result:2}}\""));

        Assert.Equal("battery {{result:2}}%, files {{result:1}}, again {{result:2}}", source.Text);
        Assert.Equal([2, 1], source.CallNumbers);
    }

    // the rules reject both, the model gets the reason
    [Theory]
    [InlineData("[\"{{result:1}}\"]")]
    [InlineData("{\"path\":\"{{result:1}}\"}")]
    [InlineData("not json")]
    [InlineData("")]
    public void ReferenceInsideAnObjectOrAnArrayAndBrokenJsonStayLiterals(string json)
    {
        Assert.Equal(new LiteralSource(json), ArgumentSourceParser.Parse(json));
    }

    [Fact]
    public void TemplateIsFilledWithTextsWithoutQuotesAndOtherResultsAsJson()
    {
        var results = new Dictionary<int, string> { [1] = "\"/notes\"", [2] = "87", [3] = "[\"a\",\"b\"]" };

        var text = ResultTemplate.Fill("{{result:1}}: {{result:2}}% {{result:3}}", n => results[n]);

        Assert.Equal("/notes: 87% [\"a\",\"b\"]", text);
    }
}

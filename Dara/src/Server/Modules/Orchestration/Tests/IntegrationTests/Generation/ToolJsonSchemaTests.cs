using System.Text.Json.Nodes;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using static Dara.Server.Modules.Orchestration.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Server.Modules.Orchestration.IntegrationTests.Generation;

public class ToolJsonSchemaTests
{
    private static string Schema(params ToolParameter[] parameters)
    {
        return ToolJsonSchema.Build(Tool(PhoneId, "Phone", "Tools.Run", parameters)).GetRawText();
    }

    private static string Node(TypeDescription type) => ToolJsonSchema.Node(type).ToJsonString();

    [Fact]
    public void ToolWithoutParametersHasAnEmptyObjectSchema()
    {
        Assert.Equal("""{"type":"object","properties":{},"required":[]}""", Schema());
    }

    [Fact]
    public void ParametersGiveDescriptionDefaultAndRequiredInTheirOrder()
    {
        var schema = Schema(
            Optional("count", new IntegerType { Minimum = 1, Maximum = 10 }, "5"),
            Required("name", new StringType()),
            Required("path", new StringType { Pattern = "/.*" }));

        Assert.Equal(
            """{"type":"object","properties":{"count":{"type":"integer","minimum":1,"maximum":10,"description":"count description","default":5},"name":{"type":"string","description":"name description"},"path":{"type":"string","pattern":"/.*","description":"path description"}},"required":["name","path"]}""",
            schema);
    }

    [Fact]
    public void EveryConstraintGivesItsKeyword()
    {
        Assert.Equal("""{"type":"string","format":"date","pattern":"[0-9]*","minLength":1,"maxLength":5}""",
            Node(new StringType { Format = "date", Pattern = "[0-9]*", MinLength = 1, MaxLength = 5 }));
        Assert.Equal("""{"type":"number","minimum":0.5,"maximum":2}""", Node(new NumberType { Minimum = 0.5m, Maximum = 2 }));
        Assert.Equal("""{"type":"boolean"}""", Node(new BooleanType()));
        Assert.Equal("""{"type":"array","items":{"type":"integer"},"minItems":1,"maxItems":3}""",
            Node(new ArrayType(new IntegerType()) { MinItems = 1, MaxItems = 3 }));
        Assert.Equal(
            """{"type":"object","properties":{"zip":{"type":"string"},"note":{"type":"string"}},"required":["zip"],"additionalProperties":{"type":"integer"}}""",
            Node(new ObjectType([new PropertyDescription("zip", new StringType(), true), new PropertyDescription("note", new StringType(), false)])
                { AdditionalProperties = new IntegerType() }));
    }

    [Fact]
    public void NullJoinsTheTypeAndTheAllowedValues()
    {
        Assert.Equal("""{"type":["string","null"],"enum":["low","high",null]}""",
            Node(new StringType { Enum = ["low", "high"], IsNullable = true }));
        Assert.Equal("""{"type":["array","null"],"items":{"type":["integer","null"]}}""",
            Node(new ArrayType(new IntegerType { IsNullable = true }) { IsNullable = true }));
    }

    [Fact]
    public void ResultSchemaIsTheTypeOfTheResultOrNothing()
    {
        Assert.Equal("""{"type":"integer","minimum":0,"maximum":100}""", ToolJsonSchema.BuildReturns(GetLevel)!.Value.GetRawText());
        Assert.Null(ToolJsonSchema.BuildReturns(Notify));
        Assert.NotNull(JsonNode.Parse(ToolJsonSchema.Build(Notify).GetRawText())!["properties"]!["level"]!["default"]);
    }
}

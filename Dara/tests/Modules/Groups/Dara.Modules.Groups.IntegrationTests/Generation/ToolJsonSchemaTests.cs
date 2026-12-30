using System.Text.Json.Nodes;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using static Dara.Modules.Groups.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

// the order of keywords means nothing to a model, only their values are compared
public class ToolJsonSchemaTests
{
    private static JsonNode Schema(params ToolParameter[] parameters)
    {
        return JsonNode.Parse(ToolJsonSchema.Build(Tool(PhoneId, "Phone", "Tools.Run", parameters)).GetRawText())!;
    }

    private static void AssertJson(string expected, JsonNode? actual)
    {
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual?.ToJsonString());
    }

    [Fact]
    public void ToolWithoutParametersHasAnEmptyObjectSchema()
    {
        AssertJson("""{ "type": "object", "properties": {}, "required": [] }""", Schema());
    }

    [Fact]
    public void ParametersGiveDescriptionDefaultAndRequired()
    {
        var schema = Schema(
            Optional("count", new IntegerType { Minimum = 1, Maximum = 10 }, "5"),
            Required("name", new StringType()),
            Required("path", new StringType { Pattern = "/.*" }));

        AssertJson("""
            {
              "type": "object",
              "properties": {
                "count": { "type": "integer", "minimum": 1, "maximum": 10, "description": "count description", "default": 5 },
                "name": { "type": "string", "description": "name description" },
                "path": { "type": "string", "pattern": "/.*", "description": "path description" }
              },
              "required": ["name", "path"]
            }
            """, schema);
    }

    [Fact]
    public void ParametersKeepTheOrderOfTheFunction()
    {
        var schema = Schema(Required("to", new StringType()), Optional("from", new StringType(), null), Required("body", new StringType()));

        Assert.Equal(["to", "from", "body"], schema["properties"]!.AsObject().Select(p => p.Key));
    }

    [Fact]
    public void EveryConstraintGivesItsKeyword()
    {
        AssertJson("""{ "type": "string", "format": "date", "pattern": "[0-9]*", "minLength": 1, "maxLength": 5 }""",
            ToolJsonSchema.Node(new StringType { Format = "date", Pattern = "[0-9]*", MinLength = 1, MaxLength = 5 }));
        AssertJson("""{ "type": "number", "minimum": 0.5, "maximum": 2 }""",
            ToolJsonSchema.Node(new NumberType { Minimum = 0.5m, Maximum = 2 }));
        AssertJson("""{ "type": "boolean" }""", ToolJsonSchema.Node(new BooleanType()));
        AssertJson("""{ "type": "array", "items": { "type": "integer" }, "minItems": 1, "maxItems": 3 }""",
            ToolJsonSchema.Node(new ArrayType(new IntegerType()) { MinItems = 1, MaxItems = 3 }));
        AssertJson("""
            {
              "type": "object",
              "properties": { "zip": { "type": "string" }, "note": { "type": "string" } },
              "required": ["zip"],
              "additionalProperties": { "type": "integer" }
            }
            """, ToolJsonSchema.Node(new ObjectType([
                new PropertyDescription("zip", new StringType(), true),
                new PropertyDescription("note", new StringType(), false)
            ])
        { AdditionalProperties = new IntegerType() }));
    }

    [Fact]
    public void NullJoinsTheTypeAndTheAllowedValues()
    {
        AssertJson("""{ "type": ["string", "null"], "enum": ["low", "high", null] }""",
            ToolJsonSchema.Node(new StringType { Enum = ["low", "high"], IsNullable = true }));
        AssertJson("""{ "type": ["array", "null"], "items": { "type": ["integer", "null"] } }""",
            ToolJsonSchema.Node(new ArrayType(new IntegerType { IsNullable = true }) { IsNullable = true }));
    }

    [Fact]
    public void ResultSchemaIsTheTypeOfTheResultOrNothing()
    {
        AssertJson("""{ "type": "integer", "minimum": 0, "maximum": 100 }""",
            JsonNode.Parse(ToolJsonSchema.BuildReturns(GetLevel)!.Value.GetRawText()));
        Assert.Null(ToolJsonSchema.BuildReturns(Notify));
    }
}

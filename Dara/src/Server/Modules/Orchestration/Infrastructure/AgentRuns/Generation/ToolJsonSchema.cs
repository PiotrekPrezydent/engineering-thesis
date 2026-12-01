using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

// the only place that knows json schema: the type of a tool in the shape microsoft.extensions.ai gives from reflection
internal static class ToolJsonSchema
{
    public static JsonElement Build(RunTool tool)
    {
        var properties = new JsonObject();

        foreach (var parameter in tool.Parameters)
        {
            var node = Node(parameter.Type);
            if (!string.IsNullOrWhiteSpace(parameter.Description))
                node["description"] = parameter.Description;

            // the device puts this value when the model leaves the parameter out
            if (parameter.DefaultJson is not null)
                node["default"] = JsonNode.Parse(parameter.DefaultJson);

            properties[parameter.Name] = node;
        }

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = new JsonArray(tool.Parameters.Where(p => p.IsRequired).Select(p => (JsonNode?)p.Name).ToArray())
        };

        return JsonSerializer.SerializeToElement(schema);
    }

    // null for a function without a result
    public static JsonElement? BuildReturns(RunTool tool)
    {
        return tool.Returns is null ? null : JsonSerializer.SerializeToElement(Node(tool.Returns));
    }

    public static JsonObject Node(TypeDescription type)
    {
        var node = type switch
        {
            StringType s => Keywords("string",
                ("format", s.Format),
                ("pattern", s.Pattern),
                ("minLength", s.MinLength),
                ("maxLength", s.MaxLength),
                ("enum", s.Enum is null ? null : new JsonArray(s.Enum.Select(v => (JsonNode?)v).ToArray()))),
            IntegerType i => Keywords("integer", ("minimum", i.Minimum), ("maximum", i.Maximum)),
            NumberType n => Keywords("number", ("minimum", n.Minimum), ("maximum", n.Maximum)),
            BooleanType => Keywords("boolean"),
            ArrayType a => Keywords("array", ("items", Node(a.Items)), ("minItems", a.MinItems), ("maxItems", a.MaxItems)),
            ObjectType o => Keywords("object",
                ("properties", new JsonObject(o.Properties.Select(p => KeyValuePair.Create(p.Name, (JsonNode?)Node(p.Type))))),
                ("required", new JsonArray(o.Properties.Where(p => p.IsRequired).Select(p => (JsonNode?)p.Name).ToArray())),
                ("additionalProperties", o.AdditionalProperties is null ? null : Node(o.AdditionalProperties))),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "unknown type")
        };

        // null joins the type, and the allowed values when there are any
        if (type.IsNullable)
        {
            node["type"] = new JsonArray(node["type"]!.GetValue<string>(), "null");
            (node["enum"] as JsonArray)?.Add(null);
        }

        return node;
    }

    // keywords without a value are left out
    private static JsonObject Keywords(string typeName, params (string Key, object? Value)[] keywords)
    {
        var node = new JsonObject { ["type"] = typeName };

        foreach (var (key, value) in keywords)
        {
            switch (value)
            {
                case null:
                    break;
                case JsonNode child:
                    node[key] = child;
                    break;
                case string text:
                    node[key] = text;
                    break;
                case int number:
                    node[key] = number;
                    break;
                case long number:
                    node[key] = number;
                    break;
                case decimal number:
                    node[key] = number;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(keywords), value, $"keyword {key} has an unknown value type");
            }
        }

        return node;
    }
}

using System.Text.Json;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.Components.Plugins;

// a compact text of a type read from the plugin file (kind, nullable, constraints, fields, item type) and the value of a
// setting of an installation between the text of a field and its json
public static class TypeText
{
    public static string Describe(TypeDescription type)
    {
        var kind = type.Kind switch
        {
            TypeKind.Array => $"array of {(type.Items is null ? "any" : Describe(type.Items))}",
            TypeKind.Object => DescribeObject(type),
            _ => type.Kind.ToString().ToLowerInvariant()
        };

        var parts = new List<string>();
        if (type.Format is not null) parts.Add($"format {type.Format}");
        if (type.Pattern is not null) parts.Add($"pattern {type.Pattern}");
        if (type.MinLength is not null) parts.Add($"min length {type.MinLength}");
        if (type.MaxLength is not null) parts.Add($"max length {type.MaxLength}");
        if (type.Minimum is not null) parts.Add($"min {type.Minimum}");
        if (type.Maximum is not null) parts.Add($"max {type.Maximum}");
        if (type.MinItems is not null) parts.Add($"min items {type.MinItems}");
        if (type.MaxItems is not null) parts.Add($"max items {type.MaxItems}");
        if (type.Enum is { Count: > 0 }) parts.Add($"one of {string.Join(", ", type.Enum)}");

        var text = kind + (type.Nullable ? "?" : "");
        return parts.Count == 0 ? text : $"{text} ({string.Join("; ", parts)})";
    }

    private static string DescribeObject(TypeDescription type)
    {
        if (type.Properties is { Count: > 0 })
            return "object { " + string.Join(", ", type.Properties.Select(p => $"{p.Name}{(p.Required ? "" : "?")}: {Describe(p.Type)}")) + " }";
        if (type.AdditionalProperties is not null)
            return $"object of {Describe(type.AdditionalProperties)}";
        return "object";
    }

    // json text of a value -> text for an input
    public static string ToEditText(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "null")
            return "";
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString() ?? "" : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    // text of an input -> json text of a value by the kind; an empty text of a nullable type is null
    public static string ToJson(string text, TypeDescription type)
    {
        if (string.IsNullOrWhiteSpace(text) && type.Nullable)
            return "null";
        return type.Kind switch
        {
            TypeKind.String => JsonSerializer.Serialize(text),
            TypeKind.Boolean => text.Trim().ToLowerInvariant(),
            _ => text.Trim()
        };
    }

    // the json of a field, or the sentence why the text is no value of the type; the server checks the rest
    public static string? TryToJson(string text, TypeDescription type, out string json)
    {
        json = ToJson(text, type);
        if (json == "null")
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var kind = document.RootElement.ValueKind;
            var fits = type.Kind switch
            {
                TypeKind.Integer => kind == JsonValueKind.Number && document.RootElement.TryGetInt64(out _),
                TypeKind.Number => kind == JsonValueKind.Number,
                TypeKind.Boolean => kind is JsonValueKind.True or JsonValueKind.False,
                TypeKind.Object => kind == JsonValueKind.Object,
                TypeKind.Array => kind == JsonValueKind.Array,
                _ => true
            };
            return fits ? null : $"Enter a value of the type {Describe(type)}.";
        }
        catch (JsonException)
        {
            return type.Kind is TypeKind.Object or TypeKind.Array or TypeKind.Any
                ? "Enter the value as json."
                : $"Enter a value of the type {Describe(type)}.";
        }
    }
}

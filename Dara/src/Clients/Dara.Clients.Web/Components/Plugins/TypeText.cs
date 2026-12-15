using System.Text.Json;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.Components.Plugins;

// a compact text of a type read from the plugin file: kind, nullable, constraints, fields, item type (read only)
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
}

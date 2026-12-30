using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.BuildingBlocks.Infrastructure.Common.Extensions;

// value objects as one json column; the tracker compares json text, because a record with a list does not compare by
// value, and its snapshot is a json copy, so lists changed in place are seen too
public static class JsonColumnExtensions
{
    // a module with polymorphic types adds them with JsonSubtypes; a computed property is not stored
    public static readonly JsonSerializerOptions DefaultOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        IgnoreReadOnlyProperties = true,
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static PropertyBuilder<T> HasJsonConversion<T>(this PropertyBuilder<T> builder, JsonSerializerOptions? options = null)
    {
        options ??= DefaultOptions;
        return builder.HasConversion(
            value => ToJson(value, options),
            json => FromJson<T>(json, options),
            new ValueComparer<T>(
                (left, right) => ToJson(left, options) == ToJson(right, options),
                value => ToJson(value, options).GetHashCode(),
                value => FromJson<T>(ToJson(value, options), options)));
    }

    public static string ToJson<T>(T value, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Serialize(value, options ?? DefaultOptions);
    }

    public static T FromJson<T>(string json, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize<T>(json, options ?? DefaultOptions)!;
    }
}

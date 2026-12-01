using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns;
using Dara.Server.Modules.Orchestration.Infrastructure.Types;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Server.Modules.Orchestration.Infrastructure;

// value objects as one json column; the tracker compares json text, because a record with a list does not compare by
// value, and its snapshot is a json copy, so lists changed in place are seen too
internal static class JsonColumnExtensions
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { TypeDescriptionPolymorphism.Apply, ArgumentSourcePolymorphism.Apply }
        }
    };

    public static PropertyBuilder<T> HasJsonConversion<T>(this PropertyBuilder<T> builder)
    {
        return builder.HasConversion(
            value => ToJson(value),
            json => FromJson<T>(json),
            new ValueComparer<T>(
                (left, right) => ToJson(left) == ToJson(right),
                value => ToJson(value).GetHashCode(),
                value => FromJson<T>(ToJson(value))));
    }

    public static string ToJson<T>(T value)
    {
        return JsonSerializer.Serialize(value, JsonOptions);
    }

    public static T FromJson<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, JsonOptions)!;
    }
}

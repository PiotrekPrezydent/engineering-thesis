using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Dara.BuildingBlocks.Infrastructure.Common.Json;

// the subtypes of value objects with their names in json; the infrastructure of a module declares them for its columns and
// messages, so its domain has no json attributes
public static class JsonSubtypes
{
    // the same options, which also know the given subtypes
    public static JsonSerializerOptions With(JsonSerializerOptions options, params IEnumerable<Action<JsonTypeInfo>> subtypes)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        foreach (var apply in subtypes)
            resolver.Modifiers.Add(apply);

        return new JsonSerializerOptions(options) { TypeInfoResolver = resolver };
    }

    public static Action<JsonTypeInfo> Of<TBase>(string discriminator, params (Type Type, string Name)[] subtypes)
    {
        return typeInfo =>
        {
            if (typeInfo.Type != typeof(TBase))
                return;

            var options = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = discriminator };
            foreach (var (type, name) in subtypes)
                options.DerivedTypes.Add(new JsonDerivedType(type, name));

            typeInfo.PolymorphismOptions = options;
        };
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Infrastructure.Types;

// the domain has no json attributes on types, so the subtypes of a type descriptor are declared here; the discriminator is
// the json type the subtype describes
internal static class TypeDescriptorPolymorphism
{
    private const string DiscriminatorName = "kind";

    // for columns with signatures; the key of a method is computed, so it is not stored
    public static readonly JsonSerializerOptions JsonOptions = new(JsonColumnExtensions.DefaultOptions)
    {
        IgnoreReadOnlyProperties = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { Apply } }
    };

    private static void Apply(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(TypeDescriptor))
        {
            return;
        }

        typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = DiscriminatorName,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
            DerivedTypes =
            {
                new JsonDerivedType(typeof(StringType), "string"),
                new JsonDerivedType(typeof(IntegerType), "integer"),
                new JsonDerivedType(typeof(NumberType), "number"),
                new JsonDerivedType(typeof(BooleanType), "boolean"),
                new JsonDerivedType(typeof(ArrayType), "array"),
                new JsonDerivedType(typeof(ObjectType), "object")
            }
        };
    }
}

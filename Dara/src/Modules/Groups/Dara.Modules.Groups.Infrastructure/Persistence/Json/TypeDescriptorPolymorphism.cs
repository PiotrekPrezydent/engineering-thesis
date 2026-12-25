using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Infrastructure.Persistence.Json;

// a type descriptor is only stored in columns, so its subtypes are declared here; types that wait in a queue have json attributes
// in the domain. The discriminator is the json type the subtype describes, the same as in plugins
internal static class TypeDescriptorPolymorphism
{
    private const string DiscriminatorName = "kind";

    // for columns with tools: installations of a member, snapshots of a run and the called tool
    public static readonly JsonSerializerOptions JsonOptions = new(JsonColumnExtensions.DefaultOptions)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { Apply } }
    };

    private static void Apply(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(TypeDescriptor))
            return;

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

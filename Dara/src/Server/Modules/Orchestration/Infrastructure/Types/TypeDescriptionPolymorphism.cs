using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Infrastructure.Types;

// the domain has no json attributes, so the subtypes of a type description are declared here; the discriminator is the
// json type the subtype describes, the same as in plugins
internal static class TypeDescriptionPolymorphism
{
    public const string DiscriminatorName = "kind";

    public static void Apply(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(TypeDescription))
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

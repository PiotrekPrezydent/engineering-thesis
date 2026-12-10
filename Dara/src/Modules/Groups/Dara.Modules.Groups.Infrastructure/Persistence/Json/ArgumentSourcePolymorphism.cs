using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;

namespace Dara.Modules.Groups.Infrastructure.Persistence.Json;

// the subtypes of an argument source for the json column of a plan step; the numbers of calls are computed, not stored
internal static class ArgumentSourcePolymorphism
{
    private const string DiscriminatorName = "source";

    // for the call of a plan step
    public static readonly JsonSerializerOptions JsonOptions = new(JsonColumnExtensions.DefaultOptions)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { Apply } }
    };

    private static void Apply(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind == JsonTypeInfoKind.Object && typeof(ArgumentSource).IsAssignableFrom(typeInfo.Type))
        {
            var computed = typeInfo.Properties.Where(p => p.Name == nameof(ArgumentSource.CallNumbers)).ToList();
            foreach (var property in computed)
                typeInfo.Properties.Remove(property);
        }

        if (typeInfo.Type != typeof(ArgumentSource))
            return;

        typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = DiscriminatorName,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
            DerivedTypes =
            {
                new JsonDerivedType(typeof(LiteralSource), "literal"),
                new JsonDerivedType(typeof(CallResultSource), "result"),
                new JsonDerivedType(typeof(TemplateSource), "template")
            }
        };
    }
}

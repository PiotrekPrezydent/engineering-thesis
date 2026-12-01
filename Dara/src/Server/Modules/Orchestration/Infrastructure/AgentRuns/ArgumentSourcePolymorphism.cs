using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns;

// the subtypes of an argument source for the json column of a plan step; the numbers of calls are computed, not stored
internal static class ArgumentSourcePolymorphism
{
    public const string DiscriminatorName = "source";

    public static void Apply(JsonTypeInfo typeInfo)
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

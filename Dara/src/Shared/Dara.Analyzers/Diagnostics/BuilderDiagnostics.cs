#nullable enable

using Microsoft.CodeAnalysis;

namespace Dara.Analyzers.Diagnostics;

// a mistake in the use of [GenerateBuilder] is an error at its place in the code, not generated code that does not compile
public static class BuilderDiagnostics
{
    private const string Category = "Dara.Builders";

    public static readonly DiagnosticDescriptor GenerationFailed = new("DARA001", "The generator of a builder failed",
        "The builder of {0} was not generated: {1}", Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedClass = new("DARA002", "The class cannot have a generated builder",
        "{0} cannot have a generated builder: {1}", Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedProperty = new("DARA003", "The builder cannot set the property",
        "The builder of {0} cannot set {1}: {2}", Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidRepeatedType = new("DARA004", "The type of ObsoleteMethodOnRepeatedType does not fit the property",
        "ObsoleteMethodOnRepeatedType of {0} cannot use {1}: {2}", Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}

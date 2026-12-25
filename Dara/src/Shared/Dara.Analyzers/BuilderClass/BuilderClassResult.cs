#nullable enable

using Dara.Analyzers.Common;
using Dara.Analyzers.Diagnostics;

namespace Dara.Analyzers.BuilderClass;

// without a specification when the class cannot have a builder
public record BuilderClassResult(BuilderClassSpecification? Specification, EquatableArray<DiagnosticInfo> Diagnostics);

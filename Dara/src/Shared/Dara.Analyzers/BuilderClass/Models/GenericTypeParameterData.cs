using Dara.Analyzers.Common;

namespace Dara.Analyzers.BuilderClass.Models;

public record GenericTypeParameterData(GenericConstraints Constraints, EquatableArray<string> ConstraintTypesFullNames, bool IsCovariant);
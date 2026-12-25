using Dara.Analyzers.Common;

namespace Dara.Analyzers.BuilderClass.Models;

public record SimpleTypeData(string Name, string Namespace, GenericConstraints SatisfiedGenericConstraints) : TypeData(Name, Namespace, SatisfiedGenericConstraints);

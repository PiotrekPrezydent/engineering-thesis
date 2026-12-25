namespace Dara.Analyzers.BuilderClass.Methods;

public record GenericMethodData(string ArgumentsDeclaration, string WhereStatement, BaseMethodData BaseMethodData) : IBuilderMethodData;

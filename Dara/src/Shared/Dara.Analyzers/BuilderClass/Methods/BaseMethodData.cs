namespace Dara.Analyzers.BuilderClass.Methods;

public record BaseMethodData(string MethodName,string PropertyName, string ParameterType, string ParameterName, bool AddObsoleteAttribute = false) : IBuilderMethodData;

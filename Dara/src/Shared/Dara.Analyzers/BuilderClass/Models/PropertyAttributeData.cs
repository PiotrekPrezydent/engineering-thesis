namespace Dara.Analyzers.BuilderClass.Models;

public abstract record PropertyAttributeData();

public record ObsoleteMethodOnRepeatedTypeAttributeData(TypeData NonRepeatableTypeData) : PropertyAttributeData;
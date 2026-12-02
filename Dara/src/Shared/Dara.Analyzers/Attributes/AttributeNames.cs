namespace Dara.Analyzers.Attributes;

public static class AttributeNames
{
    public const string AttributesNamespace = "Dara.Analyzers.Attributes";

    public const string GenerateBuilderAttributeName = "GenerateBuilderAttribute";

    public const string BuilderMethodNameAttributeName = "BuilderMethodNameAttribute";

    public const string ObsoleteMethodOnRepeatedTypeAttributeName = "ObsoleteMethodOnRepeatedTypeAttribute";
    public static string GetFullyQualifiedName(string className) => AttributesNamespace + "." + className;
}



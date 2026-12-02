using System.Reflection;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// attributes under metadata load context are data, recognized by the full name of their type
internal static class CustomAttributeDataExtensions
{
    public const string CompilerServices = "System.Runtime.CompilerServices.";
    public const string DataAnnotations = "System.ComponentModel.DataAnnotations.";
    public const string Description = "System.ComponentModel.DescriptionAttribute";

    public static CustomAttributeData? Find(this IList<CustomAttributeData> attributes, string fullName)
    {
        return attributes.FirstOrDefault(a => a.AttributeType.FullName == fullName);
    }

    public static bool Has(this IList<CustomAttributeData> attributes, string fullName)
    {
        return attributes.Find(fullName) is not null;
    }

    public static string? StringArgument(this IList<CustomAttributeData> attributes, string fullName)
    {
        return attributes.Find(fullName)?.ConstructorArguments.FirstOrDefault().Value as string;
    }

    public static object? Named(this CustomAttributeData attribute, string name)
    {
        return attribute.NamedArguments.FirstOrDefault(a => a.MemberName == name).TypedValue.Value;
    }
}

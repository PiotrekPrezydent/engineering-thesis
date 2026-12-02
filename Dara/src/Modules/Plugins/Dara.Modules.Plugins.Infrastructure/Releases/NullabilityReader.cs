using System.Collections.ObjectModel;
using System.Reflection;
using static Dara.Modules.Plugins.Infrastructure.Releases.CustomAttributeDataExtensions;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// nullability of reference types from compiler attributes; NullabilityInfoContext is wrong for Nullable<T> under
// metadata load context, so value types are recognized by Nullable`1 elsewhere
internal static class NullabilityReader
{
    // 0 oblivious, 1 not null, 2 nullable; the index is 1 for T of Task<T> and ValueTask<T>
    public static byte Read(ParameterInfo parameter, int index)
    {
        var attribute = parameter.GetCustomAttributesData().Find(CompilerServices + "NullableAttribute");
        if (attribute is not null)
        {
            var value = attribute.ConstructorArguments[0].Value;
            if (value is byte single)
            {
                return single;
            }

            var bytes = (ReadOnlyCollection<CustomAttributeTypedArgument>)value!;
            return index < bytes.Count ? (byte)bytes[index].Value! : (byte)0;
        }

        // the nearest context of the method or of a class around it
        for (MemberInfo? member = parameter.Member; member is not null; member = member.DeclaringType)
        {
            var context = member.GetCustomAttributesData().Find(CompilerServices + "NullableContextAttribute");
            if (context is not null)
            {
                return (byte)context.ConstructorArguments[0].Value!;
            }
        }

        return 0;
    }
}

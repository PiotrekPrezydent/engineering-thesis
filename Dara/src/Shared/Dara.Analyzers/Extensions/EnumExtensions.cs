using System;
using System.Linq;

namespace Dara.Analyzers.Extensions;

public static class EnumExtensions
{
    public static T[] FlagsToArray<T>(this T enumValue) where T : Enum
    {
        return Enum.GetValues(typeof(T)).Cast<T>().Where(e=>enumValue.HasFlag(e)).ToArray();
    }
}

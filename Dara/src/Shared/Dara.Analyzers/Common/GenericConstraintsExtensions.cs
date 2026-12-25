using System;

namespace Dara.Analyzers.Common;

public static class GenericConstraintsExtensions
{
    public static string ConstraintAsString(this GenericConstraints constraint)
    {
        return constraint switch
        {
            GenericConstraints.None => string.Empty,
            GenericConstraints.New => "new()",
            GenericConstraints.NotNull => "notnull",
            GenericConstraints.Class => "class",
            GenericConstraints.Unmanaged => "unmanaged",
            GenericConstraints.Struct => "struct",
            _ => throw new ArgumentException($"unexpected constraint {constraint}")
        };
    }
}

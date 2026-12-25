using System;

namespace Dara.Analyzers.Common;

[Flags]
public enum GenericConstraints
{
    None = 0,
    New = 1 << 0,
    NotNull = 1 << 1,
    Class = 1 << 2,
    Unmanaged = 1 << 3,
    Struct = 1 << 4,
}

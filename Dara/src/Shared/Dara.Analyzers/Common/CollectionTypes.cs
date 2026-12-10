using System.Collections.Generic;

namespace Dara.Analyzers.Common;

public static class CollectionTypes
{
    public static readonly string[] FullNames = new[]
    {
        typeof(List<>).FullName,
        typeof(IReadOnlyList<>).FullName,
        typeof(IEnumerable<>).FullName,
    };
}
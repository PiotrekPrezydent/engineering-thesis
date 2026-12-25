#nullable enable

using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Dara.Analyzers.Diagnostics;

// a Location keeps its whole syntax tree and is never equal to the one of the next run, so the results keep this
public record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo? Of(ISymbol symbol)
    {
        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource);
        return location?.SourceTree is { } tree ? new LocationInfo(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span) : null;
    }

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}

using System.Globalization;
using System.Text;
using Dara.Plugins.QrCode.Encoding;

namespace Dara.Plugins.QrCode.Rendering;

// a QR code as SVG text: a white square with the quiet zone of the standard and one black path of all dark modules
internal static class SvgQr
{
    private const int QuietZone = 4;
    private const int PixelsPerModule = 8;

    public static string Render(QrMatrix matrix)
    {
        var size = matrix.Size + 2 * QuietZone;
        var path = new StringBuilder();
        for (var y = 0; y < matrix.Size; y++)
        {
            for (var x = 0; x < matrix.Size; x++)
            {
                if (matrix.IsDark(x, y))
                    path.Append(CultureInfo.InvariantCulture, $"M{x + QuietZone},{y + QuietZone}h1v1h-1z");
            }
        }

        var pixels = size * PixelsPerModule;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size} {size}" width="{pixels}" height="{pixels}" shape-rendering="crispEdges">
            <rect width="{size}" height="{size}" fill="#ffffff"/>
            <path d="{path}" fill="#000000"/>
            </svg>

            """);
    }
}

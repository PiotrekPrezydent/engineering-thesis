using System.Text;
using Dara.Plugins.QrCode.Encoding;

namespace Dara.Plugins.QrCode.Rendering;

// a QR code as text for the console: with half blocks one character holds two modules one above the other, with # two
// characters hold one module, so the modules stay about square; a quiet zone of light modules around it, and inverted
// colours for dark consoles, where a printed character looks light
internal static class ConsoleQr
{
    private const int QuietZone = 2;

    public static string Render(QrMatrix matrix, bool useBlockCharacters, bool invertColors)
    {
        var size = matrix.Size + 2 * QuietZone;
        var text = new StringBuilder();
        if (useBlockCharacters)
        {
            for (var y = 0; y < size; y += 2)
            {
                for (var x = 0; x < size; x++)
                {
                    var top = Printed(matrix, x, y, size, invertColors);
                    var bottom = Printed(matrix, x, y + 1, size, invertColors);
                    text.Append(top ? bottom ? '█' : '▀' : bottom ? '▄' : ' ');
                }

                text.Append('\n');
            }
        }
        else
        {
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                    text.Append(Printed(matrix, x, y, size, invertColors) ? "##" : "  ");

                text.Append('\n');
            }
        }

        return text.ToString().TrimEnd('\n');
    }

    // a printed character stands for a dark module, or for a light one when the colours are inverted
    private static bool Printed(QrMatrix matrix, int x, int y, int size, bool invertColors)
    {
        if (y >= size)
            return false;

        var codeX = x - QuietZone;
        var codeY = y - QuietZone;
        var dark = codeX >= 0 && codeY >= 0 && codeX < matrix.Size && codeY < matrix.Size && matrix.IsDark(codeX, codeY);
        return dark != invertColors;
    }
}

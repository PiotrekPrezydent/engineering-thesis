using System.Globalization;
using System.Text;

namespace Dara.Plugins.Announcer.Rendering;

// 5x5 font of # and the wrapping of big text to a width
internal static class BigLetters
{
    private const int GlyphWidth = 5;
    private const int GlyphHeight = 5;
    private const string AllowedMarks = ". , ! ? - : ' /";

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['A'] = [" ### ", "#   #", "#####", "#   #", "#   #"],
        ['B'] = ["#### ", "#   #", "#### ", "#   #", "#### "],
        ['C'] = [" ####", "#    ", "#    ", "#    ", " ####"],
        ['D'] = ["#### ", "#   #", "#   #", "#   #", "#### "],
        ['E'] = ["#####", "#    ", "#### ", "#    ", "#####"],
        ['F'] = ["#####", "#    ", "#### ", "#    ", "#    "],
        ['G'] = [" ####", "#    ", "#  ##", "#   #", " ####"],
        ['H'] = ["#   #", "#   #", "#####", "#   #", "#   #"],
        ['I'] = ["#####", "  #  ", "  #  ", "  #  ", "#####"],
        ['J'] = ["  ###", "   # ", "   # ", "#  # ", " ##  "],
        ['K'] = ["#   #", "#  # ", "###  ", "#  # ", "#   #"],
        ['L'] = ["#    ", "#    ", "#    ", "#    ", "#####"],
        ['M'] = ["#   #", "## ##", "# # #", "#   #", "#   #"],
        ['N'] = ["#   #", "##  #", "# # #", "#  ##", "#   #"],
        ['O'] = [" ### ", "#   #", "#   #", "#   #", " ### "],
        ['P'] = ["#### ", "#   #", "#### ", "#    ", "#    "],
        ['Q'] = [" ### ", "#   #", "# # #", "#  # ", " ## #"],
        ['R'] = ["#### ", "#   #", "#### ", "#  # ", "#   #"],
        ['S'] = [" ####", "#    ", " ### ", "    #", "#### "],
        ['T'] = ["#####", "  #  ", "  #  ", "  #  ", "  #  "],
        ['U'] = ["#   #", "#   #", "#   #", "#   #", " ### "],
        ['V'] = ["#   #", "#   #", "#   #", " # # ", "  #  "],
        ['W'] = ["#   #", "#   #", "# # #", "## ##", "#   #"],
        ['X'] = ["#   #", " # # ", "  #  ", " # # ", "#   #"],
        ['Y'] = ["#   #", " # # ", "  #  ", "  #  ", "  #  "],
        ['Z'] = ["#####", "   # ", "  #  ", " #   ", "#####"],
        ['0'] = [" ### ", "#  ##", "# # #", "##  #", " ### "],
        ['1'] = ["  #  ", " ##  ", "  #  ", "  #  ", " ### "],
        ['2'] = [" ### ", "#   #", "  ## ", " #   ", "#####"],
        ['3'] = ["#### ", "    #", " ### ", "    #", "#### "],
        ['4'] = ["#   #", "#   #", "#####", "    #", "    #"],
        ['5'] = ["#####", "#    ", "#### ", "    #", "#### "],
        ['6'] = [" ### ", "#    ", "#### ", "#   #", " ### "],
        ['7'] = ["#####", "   # ", "  #  ", " #   ", " #   "],
        ['8'] = [" ### ", "#   #", " ### ", "#   #", " ### "],
        ['9'] = [" ### ", "#   #", " ####", "    #", " ### "],
        [' '] = ["     ", "     ", "     ", "     ", "     "],
        ['.'] = ["     ", "     ", "     ", "     ", "  #  "],
        [','] = ["     ", "     ", "     ", "  #  ", " #   "],
        ['!'] = ["  #  ", "  #  ", "  #  ", "     ", "  #  "],
        ['?'] = [" ### ", "#   #", "  ## ", "     ", "  #  "],
        ['-'] = ["     ", "     ", " ### ", "     ", "     "],
        [':'] = ["     ", "  #  ", "     ", "  #  ", "     "],
        ['\''] = ["  #  ", "  #  ", "     ", "     ", "     "],
        ['/'] = ["    #", "   # ", "  #  ", " #   ", "#    "]
    };

    // upper case, diacritics folded to the base letter; any other character is refused
    public static string Fold(string text)
    {
        var decomposed = text.ToUpperInvariant().Replace('Ł', 'L').Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (!Font.ContainsKey(character))
                throw new ArgumentException($"the text may hold only letters A-Z, digits, spaces and the marks {AllowedMarks}", nameof(text));

            folded.Append(character);
        }

        return folded.ToString();
    }

    // lines of the big text, wrapped at word boundaries to the width; a word wider than the width is broken
    public static List<string> Render(string text, int width)
    {
        var perLine = (width + 1) / (GlyphWidth + 1);
        if (perLine < 1)
            throw new ArgumentOutOfRangeException(nameof(width), "the width is too small for a letter");

        var rows = new List<string>();
        var current = new List<char>();
        foreach (var word in Fold(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = word.Chunk(perLine).ToList();
            foreach (var piece in pieces)
            {
                if (current.Count > 0 && current.Count + 1 + piece.Length > perLine)
                {
                    Flush(current, rows);
                }

                if (current.Count > 0)
                    current.Add(' ');

                current.AddRange(piece);
            }
        }

        Flush(current, rows);
        return rows;
    }

    private static void Flush(List<char> characters, List<string> rows)
    {
        if (characters.Count == 0)
            return;

        if (rows.Count > 0)
            rows.Add(string.Empty);

        for (var row = 0; row < GlyphHeight; row++)
            rows.Add(string.Join(" ", characters.Select(character => Font[character][row])).TrimEnd());

        characters.Clear();
    }
}

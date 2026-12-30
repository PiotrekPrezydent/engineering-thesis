using System.Text;

namespace Dara.Clients.Cli.Input;

// splits a typed line into words: words in "..." or '...' stay one argument (single quotes let json be typed as it is),
// \" is a quote inside double quotes. A quote opens only at the start of a word or of the value of --option=, so the text
// of a message may have an apostrophe (what's) or a quote inside a word
public static class CommandLineTokenizer
{
    public static IReadOnlyList<string> Split(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var inWord = false;
        char? quote = null;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quote != null)
            {
                if (c == quote)
                    quote = null;
                else if (quote == '"' && c == '\\' && i + 1 < line.Length && line[i + 1] == '"')
                    word.Append(line[++i]);
                else
                    word.Append(c);
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (inWord)
                    words.Add(word.ToString());
                word.Clear();
                inWord = false;
                continue;
            }

            if (c is '"' or '\'' && (!inWord || IsOptionWithoutValue(word)))
                quote = c;
            else
                word.Append(c);
            inWord = true;
        }

        if (quote != null)
            throw new CommandUsageException($"the quote {quote} is not closed");

        if (inWord)
            words.Add(word.ToString());

        return words;
    }

    // --name= typed so far, the value comes next
    private static bool IsOptionWithoutValue(StringBuilder word)
    {
        var text = word.ToString();
        return text.StartsWith("--", StringComparison.Ordinal) && text.IndexOf('=') == text.Length - 1;
    }
}

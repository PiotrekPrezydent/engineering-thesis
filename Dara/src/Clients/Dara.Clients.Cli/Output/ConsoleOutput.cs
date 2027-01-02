using System.Text;

namespace Dara.Clients.Cli.Output;

// the only place that writes to the console: the lines of commands, errors and the events that come in the background
// share one lock, so they never tear each other apart; a line written while the shell waits for input goes above the
// prompt and the prompt is written again. A text with lines of its own goes on behind a mark. Tests give writers of their
// own instead of the console
public sealed class ConsoleOutput(TextWriter? output = null, TextWriter? error = null)
{
    private const string NextLine = "  | ";

    private readonly Lock _lock = new();
    private string? _prompt;

    private TextWriter Out => output ?? Console.Out;

    public void Line(string text = "")
    {
        Write([text], Out);
    }

    public void Lines(IEnumerable<string> lines)
    {
        Write(lines, Out);
    }

    public void Error(string text)
    {
        Errors([text]);
    }

    public void Errors(IEnumerable<string> lines)
    {
        Write(lines, error ?? Console.Error);
    }

    // the first row is the header, columns are padded to the widest value and a value stays in its line; ids are written
    // whole, so they can be copied
    public void Table(string whenEmpty, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var table = new List<string[]> { header.ToArray() };
        table.AddRange(rows.Select(row => row.Select(value => InOneLine(value ?? "-")).ToArray()));
        if (table.Count == 1)
        {
            Line(whenEmpty);
            return;
        }

        var widths = Enumerable.Range(0, header.Count)
            .Select(column => table.Max(row => column < row.Length ? row[column].Length : 0))
            .ToArray();
        Lines(table.Select(row => string.Join("  ", row.Select((value, column) => value.PadRight(widths[column]))).TrimEnd()));
    }

    // a time of the server (UTC) in the local time of this computer
    public static string Time(DateTime time)
    {
        return (time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time).ToString("yyyy-MM-dd HH:mm");
    }

    // the shell or a question waits for input
    public void ShowPrompt(string prompt)
    {
        lock (_lock)
        {
            _prompt = Visible(prompt);
            Out.Write(_prompt);
        }
    }

    // the answer was read; an answer the console did not echo (redirected input, a hidden secret) is written here, so the
    // next line starts on a line of its own
    public void EndPrompt(string? notEchoed = null)
    {
        lock (_lock)
        {
            _prompt = null;
            if (notEchoed != null)
                Out.WriteLine(notEchoed);
        }
    }

    private void Write(IEnumerable<string> lines, TextWriter writer)
    {
        lock (_lock)
        {
            if (_prompt != null)
                Out.WriteLine();

            foreach (var line in lines)
                writer.WriteLine(Visible(line));

            if (_prompt != null)
                Out.Write(_prompt);
        }
    }

    private static string InOneLine(string value)
    {
        return value.ReplaceLineEndings(" ").Replace('\t', ' ');
    }

    // prompts, names and results come from other people, models and plugins: a control character could move the cursor and
    // write over a plan that waits for the approval, a direction mark could turn its text around, so both show as \u001b;
    // a next line without its mark could look like another step of the plan
    private static string Visible(string text)
    {
        text = text.ReplaceLineEndings("\n");
        var visible = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (IsHidden(c))
                visible.Append($"\\u{(int)c:x4}");
            else
                visible.Append(c);
        }

        return visible.Replace("\n", Environment.NewLine + NextLine).ToString();
    }

    private static bool IsHidden(char c)
    {
        return char.IsControl(c) && c is not ('\n' or '\t') || c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069';
    }
}

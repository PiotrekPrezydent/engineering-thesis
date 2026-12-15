namespace Dara.Clients.Cli.Output;

// the only place that writes to the console: the lines of commands, errors and the events that come in the background
// share one lock, so they never tear each other apart; a line written while the shell waits for input goes above the
// prompt and the prompt is written again
public sealed class ConsoleOutput
{
    private readonly Lock _lock = new();
    private string? _prompt;

    public void Line(string text = "")
    {
        Write([text], Console.Out);
    }

    public void Lines(IEnumerable<string> lines)
    {
        Write(lines, Console.Out);
    }

    public void Error(string text)
    {
        Write([text], Console.Error);
    }

    // the first row is the header, columns are padded to the widest value; ids are written whole, so they can be copied
    public void Table(string whenEmpty, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var table = new List<string[]> { header.ToArray() };
        table.AddRange(rows.Select(row => row.Select(value => value ?? "-").ToArray()));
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
            _prompt = prompt;
            Console.Out.Write(prompt);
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
                Console.Out.WriteLine(notEchoed);
        }
    }

    private void Write(IEnumerable<string> lines, TextWriter writer)
    {
        lock (_lock)
        {
            if (_prompt != null)
                Console.Out.WriteLine();

            foreach (var line in lines)
                writer.WriteLine(line);

            if (_prompt != null)
                Console.Out.Write(_prompt);
        }
    }
}

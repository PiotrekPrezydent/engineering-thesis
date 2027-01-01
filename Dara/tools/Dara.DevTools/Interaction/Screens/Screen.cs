using System.Text;

namespace Dara.DevTools.Interaction.Screens;

// the console of the menu. A picture is drawn over the last one on the second page of the terminal, so the menu scrolls
// nothing; messages go to the first page and stay there, and a picture covers them only after a key. A message that
// comes while a picture waits for a key (a part has ended) is shown on the picture as news
public sealed class Screen
{
    private const int NewsLines = 3;

    private const string OpenPage = "\u001b[?1049h\u001b[?25l";
    private const string ClosePage = "\u001b[?25h\u001b[?1049l";
    private const string Home = "\u001b[H";
    private const string ClearToEndOfLine = "\u001b[K";
    private const string ClearBelow = "\u001b[J";
    private const string Reset = "\u001b[0m";

    private readonly object _lock = new();
    private readonly TextWriter _output;
    private readonly Func<ConsoleKeyInfo?> _readKey;
    private readonly Action _dropKeys;
    private readonly Func<(int Width, int Height)> _size;
    private readonly List<Line> _notes = [];
    private readonly List<string> _news = [];
    private Frame? _frame;
    private bool _waiting;
    private bool _written;
    private bool _closed;

    // readKey gives null at the end of the input, dropKeys forgets the keys pressed so far
    public Screen(TextWriter output, Func<ConsoleKeyInfo?> readKey, Func<(int Width, int Height)> size, Action? dropKeys = null)
    {
        _output = output;
        _readKey = readKey;
        _size = size;
        _dropKeys = dropKeys ?? (() => { });
    }

    public int Width => _size().Width;

    // null when the console cannot show it: a redirected input or output, no escape sequences
    public static Screen? ForConsole()
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected || !EscapeSequences.TryEnable())
            return null;

        // .net writes utf-16 straight to a windows console, its code page stays as it is for the other programs in it
        if (OperatingSystem.IsWindows())
            Console.OutputEncoding = Encoding.Unicode;

        return new Screen(Console.Out, () => Console.ReadKey(intercept: true), () => (Console.WindowWidth, Console.WindowHeight), () =>
        {
            while (Console.KeyAvailable)
                Console.ReadKey(intercept: true);
        });
    }

    public void Show(Frame frame)
    {
        while (true)
        {
            lock (_lock)
            {
                if (_closed)
                    return;

                if (_frame is not null || !_written)
                {
                    if (_frame is null)
                        _output.Write(OpenPage);
                    _frame = frame;
                    Draw(frame);
                    return;
                }
            }

            Pause();
        }
    }

    // null at the end of the input and after Close
    public ConsoleKeyInfo? ReadKey()
    {
        lock (_lock)
        {
            if (_closed)
                return null;
            _waiting = true;
        }

        try
        {
            return _readKey();
        }
        finally
        {
            lock (_lock)
                _waiting = false;
        }
    }

    // a new action: its name goes before its first message, without a message nothing is left of it
    public void Begin(string action)
    {
        lock (_lock)
        {
            _news.Clear();
            _notes.Clear();
            _notes.Add(Line.Of($"► {action}", Tone.Title));
        }
    }

    // an answer of the user, kept for the first page the same way
    public void Note(string text)
    {
        lock (_lock)
            _notes.Add(Line.Of($"  {text}", Tone.Dim));
    }

    public void Write(string text)
    {
        lock (_lock)
        {
            if (_frame is not null && _waiting)
            {
                _news.Add(text.Trim());
                if (_news.Count > NewsLines)
                    _news.RemoveAt(0);
                Draw(_frame);
                return;
            }

            LeavePage();
            if (!_written)
                _output.WriteLine();
            foreach (var note in _notes)
                _output.WriteLine(Text(note, int.MaxValue));
            _notes.Clear();
            _output.WriteLine(Color(text, ToneOf(text)));
            _output.Flush();
            _written = true;
        }
    }

    // the first page again, for good: messages are only written from now on
    public void Close()
    {
        lock (_lock)
        {
            _closed = true;
            LeavePage();
        }
    }

    private void LeavePage()
    {
        if (_frame is null)
            return;

        _frame = null;
        _output.Write(ClosePage);
        _output.Flush();
    }

    private void Pause()
    {
        lock (_lock)
        {
            _output.Write(System.Environment.NewLine + Color("  Press any key", Tone.Dim));
            _output.Flush();
        }

        // the keys pressed during the action were not meant for this
        _dropKeys();
        ReadKey();
        lock (_lock)
        {
            _output.Write($"\r{ClearToEndOfLine}");
            _written = false;
        }
    }

    private void Draw(Frame frame)
    {
        var (width, height) = _size();
        var top = frame.Top();
        IReadOnlyList<Line> bottom = _news.Count == 0 ? frame.Bottom
            : [Line.Empty, .. _news.Select(n => Line.Of($"  {n}", Tone.Warning)), .. frame.Bottom];
        var body = Visible(frame.Body(), Math.Max(1, height - top.Count - bottom.Count));
        var lines = top.Concat(body).Concat(bottom).Take(height).Select(l => Text(l, width - 1) + ClearToEndOfLine);
        _output.Write(Home + string.Join("\r\n", lines) + ClearBelow);
        _output.Flush();
    }

    private static IReadOnlyList<Line> Visible(IReadOnlyList<Line> body, int room)
    {
        if (body.Count <= room)
            return body;

        var selected = Math.Max(0, body.ToList().FindIndex(l => l.Pieces.Any(p => p.Tone == Tone.Selected)));
        var first = Math.Clamp(selected - room / 2, 0, body.Count - room);
        var visible = body.Skip(first).Take(room).ToArray();
        if (first > 0 && selected != first)
            visible[0] = Line.Of("    ↑", Tone.Dim);
        if (first + room < body.Count && selected != first + room - 1)
            visible[^1] = Line.Of("    ↓", Tone.Dim);
        return visible;
    }

    private static string Text(Line line, int width)
    {
        var text = new StringBuilder();
        foreach (var piece in line.Pieces)
        {
            var part = piece.Text.Length <= width ? piece.Text : piece.Text[..width];
            width -= part.Length;
            // a name from the server never moves the cursor
            text.Append(Color(string.Concat(part.Select(c => char.IsControl(c) ? ' ' : c)), piece.Tone));
        }

        return text.ToString();
    }

    // the marks of problems (x) and hints (i) of the commands
    private static Tone ToneOf(string message)
    {
        return message.StartsWith("x ", StringComparison.Ordinal) ? Tone.Bad
            : message.StartsWith("i ", StringComparison.Ordinal) ? Tone.Warning
            : Tone.Plain;
    }

    private static string Color(string text, Tone tone)
    {
        var code = tone switch
        {
            Tone.Title => "1;96",
            Tone.Dim => "90",
            Tone.Good => "92",
            Tone.Warning => "93",
            Tone.Bad => "91",
            Tone.Selected => "30;106",
            _ => null
        };
        return code is null || text.Length == 0 ? text : $"\u001b[{code}m{text}{Reset}";
    }
}

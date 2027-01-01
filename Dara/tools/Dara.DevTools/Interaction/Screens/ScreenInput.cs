namespace Dara.DevTools.Interaction.Screens;

// the lists and questions of Prompt on a Screen. A list: the arrows and Enter, or a typed number or command; a line of
// text: typing and Enter. Esc goes back, and so does Backspace in a list when nothing is typed
public sealed class ScreenInput
{
    private const string Program = "DARA DEVTOOLS";
    private const string Separator = "  ►  ";
    private const int LabelWidth = 30;
    private const int StateWidth = 12;
    private const int RuleWidth = 64;

    private static readonly Line Working = Line.Of("  One moment...", Tone.Dim);

    private readonly Screen _screen;
    private readonly List<string> _places = [Program];

    public ScreenInput(Screen screen)
    {
        _screen = screen;
    }

    // the state above every list and question
    public Func<IReadOnlyList<(string Name, PartState State)>>? Overview { get; set; }

    public void Enter(string place)
    {
        _places.Add(place);
        _screen.Begin(place);
    }

    public void Leave()
    {
        _places.RemoveAt(_places.Count - 1);
        _screen.Begin(_places[^1]);
    }

    public bool TryPick<T>(ChoiceList<T> list, out T chosen) where T : Choice
    {
        // the last row is the one that leaves
        var rows = list.Choices.Count + 1;
        var selected = Math.Clamp(list.Selected, 0, rows - 1);
        var typed = "";
        string? problem = null;
        while (true)
        {
            var row = selected;
            var frame = new Frame(Top, () => Body(list, row), Bottom(typed, problem, list.IsMain ? "↑↓ Move   Enter Select" : "↑↓ Move   Enter Select   Esc Back"));
            _screen.Show(frame);
            problem = null;
            var key = _screen.ReadKey();
            switch (key?.Key)
            {
                case null:
                    return Left(out chosen);

                case ConsoleKey.UpArrow:
                    selected = (selected + rows - 1) % rows;
                    typed = "";
                    break;

                case ConsoleKey.DownArrow:
                    selected = (selected + 1) % rows;
                    typed = "";
                    break;

                case ConsoleKey.Enter:
                    if (typed.Length > 0 ? list.Leaves(typed) : selected == rows - 1)
                        return Left(out chosen);

                    if ((typed.Length > 0 ? list.Find(typed) : list.Choices[selected]) is { } found)
                    {
                        _screen.Show(frame with { Bottom = [Line.Empty, Working] });
                        chosen = found;
                        return true;
                    }

                    problem = $"Nothing called {typed}";
                    typed = "";
                    break;

                // leaving the main menu stops the parts, so Esc only goes to that row
                case ConsoleKey.Escape or ConsoleKey.Backspace when typed.Length == 0:
                    if (!list.IsMain)
                        return Left(out chosen);
                    selected = rows - 1;
                    break;

                case ConsoleKey.Escape:
                    typed = "";
                    break;

                case ConsoleKey.Backspace:
                    typed = typed[..^1];
                    break;

                default:
                    if (char.IsControl(key.Value.KeyChar))
                        break;

                    typed += key.Value.KeyChar;
                    selected = list.Leaves(typed) ? rows - 1
                        : list.Find(typed) is { } match && list.Choices.ToList().IndexOf(match) is >= 0 and var index ? index
                        : selected;
                    break;
            }
        }
    }

    // null when the user went back; hint says what is allowed, problem what was wrong with the last answer
    public string? ReadText(string label, string? hint, string? problem)
    {
        var typed = "";
        while (true)
        {
            // the end of a long text stays in the window
            var room = Math.Max(8, _screen.Width - 8);
            var shown = typed.Length <= room ? typed : typed[^room..];
            List<Line> body = [Line.Of($"  {label}"), Line.Empty, new Line(new Piece("  ► ", Tone.Title), new Piece(shown), new Piece("_", Tone.Title))];
            if (hint is not null)
                body.AddRange([Line.Empty, Line.Of($"    {hint}", Tone.Dim)]);

            _screen.Show(new Frame(Top, () => body, Bottom("", problem, "Enter Accept   Esc Back")));
            var key = _screen.ReadKey();
            switch (key?.Key)
            {
                case null or ConsoleKey.Escape:
                    return null;

                case ConsoleKey.Enter:
                    return typed.Trim();

                case ConsoleKey.Backspace:
                    typed = typed.Length == 0 ? "" : typed[..^1];
                    break;

                default:
                    if (!char.IsControl(key.Value.KeyChar))
                        typed += key.Value.KeyChar;
                    break;
            }
        }
    }

    private static bool Left<T>(out T chosen)
    {
        chosen = default!;
        return false;
    }

    private IReadOnlyList<Line> Top()
    {
        List<Line> top = [Line.Empty, Line.Of("  " + string.Join(Separator, _places), Tone.Title), Line.Of("  " + new string('─', RuleWidth), Tone.Dim)];
        if (Overview is not null)
            top.Add(new Line([.. Overview().SelectMany(p => new[] { new Piece($"  {p.State.Mark} ", p.State.Tone), new Piece($"{p.Name} ", p.State == PartState.Stopped ? Tone.Dim : Tone.Plain) })]));

        top.Add(Line.Empty);
        return top;
    }

    private static List<Line> Body<T>(ChoiceList<T> list, int selected) where T : Choice
    {
        var body = new List<Line>();
        if (list.IsQuestion)
            body.AddRange([Line.Of($"  {list.Title}"), Line.Empty]);

        var width = Math.Max(LabelWidth, list.Choices.Select(c => c.Label.Length).DefaultIfEmpty().Max());
        var stateWidth = list.Choices.Any(c => c.State is not null) ? StateWidth : 0;
        for (var i = 0; i <= list.Choices.Count; i++)
        {
            var choice = i < list.Choices.Count ? list.Choices[i] : new Choice(list.LeaveLabel) { StartsGroup = true };
            if (choice.StartsGroup && i > 0)
                body.Add(Line.Empty);
            body.Add(Row(i < list.Choices.Count ? (i + 1).ToString() : list.LeaveKey, choice, width, stateWidth, i == selected));
        }

        return body;
    }

    private static Line Row(string key, Choice choice, int width, int stateWidth, bool isSelected)
    {
        var state = choice.State?.Invoke();
        var shown = state is null ? "" : $"{state.Mark} {state.Word}";
        if (isSelected)
            return new Line(new Piece("  "), new Piece($"► {key,2}  {choice.Label.PadRight(width)}  {shown.PadRight(stateWidth)}", Tone.Selected));

        return new Line(new Piece($"    {key,2}  ", Tone.Dim), new Piece(choice.Label.PadRight(width + 2)), new Piece(shown, state?.Tone ?? Tone.Plain));
    }

    private static IReadOnlyList<Line> Bottom(string typed, string? problem, string keys)
    {
        var line = problem is not null ? Line.Of($"  {problem}", Tone.Bad)
            : typed.Length > 0 ? new Line(new Piece("  ► ", Tone.Title), new Piece(typed), new Piece("_", Tone.Title))
            : Line.Empty;
        return [Line.Empty, line, Line.Of($"  {keys}", Tone.Dim)];
    }
}

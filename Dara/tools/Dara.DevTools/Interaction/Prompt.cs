using System.Globalization;
using Dara.DevTools.Interaction.Screens;

namespace Dara.DevTools.Interaction;

// the one place that reads the input: lists, numbers in a range and text. On the screen of the menu with keys, else (a
// redirected input or output, a command) as numbered lines of text, where the end of the input goes back. A wrong
// answer is asked again
public sealed class Prompt
{
    public const string Back = "0";

    private readonly TextReader _input = TextReader.Null;
    private readonly TextWriter _output = TextWriter.Null;
    private readonly Screen? _screen;
    private readonly ScreenInput? _keys;
    private Func<IReadOnlyList<(string Name, PartState State)>>? _overview;

    public Prompt(TextReader input, TextWriter output)
    {
        _input = input;
        _output = output;
    }

    public Prompt(Screen screen)
    {
        _screen = screen;
        _keys = new ScreenInput(screen);
    }

    public static Prompt ForConsole()
    {
        return new Prompt(Console.In, Console.Out);
    }

    public static Prompt ForMenu()
    {
        return Screen.ForConsole() is { } screen ? new Prompt(screen) : ForConsole();
    }

    // the state of the parts above the menu
    public Func<IReadOnlyList<(string Name, PartState State)>>? Overview
    {
        get => _overview;
        set
        {
            _overview = value;
            if (_keys is not null)
                _keys.Overview = value;
        }
    }

    public void Say(string text)
    {
        if (_screen is null)
            _output.WriteLine(text);
        else
            _screen.Write(text);
    }

    // an action of a menu begins and ends: its name is the title of its questions and of what it prints
    public void Begin(string action)
    {
        _keys?.Enter(action);
    }

    public void End()
    {
        _keys?.Leave();
    }

    // no more lists and questions, the messages stay in the console
    public void Close()
    {
        _screen?.Close();
    }

    // false when the user left the list
    public bool TryPick<T>(ChoiceList<T> list, out T chosen) where T : Choice
    {
        if (_keys is not null)
            return _keys.TryPick(list, out chosen);

        Say("");
        Say(list.Title);
        if (list.IsMain && _overview is not null)
        {
            foreach (var parts in _overview().GroupBy(p => p.State.Word, p => p.Name))
                Say($"{parts.Key}: {string.Join(", ", parts)}");
        }

        for (var i = 0; i < list.Choices.Count; i++)
            Say($"  {i + 1}. {list.Choices[i].Label}{(list.Choices[i].State is { } state ? $" {state().Word}" : "")}");
        Say($"  {list.LeaveKey}. {list.LeaveLabel}");

        while (true)
        {
            chosen = default!;
            var read = ReadLine("Choose");
            if (read is null || list.Leaves(read))
                return false;

            if (list.Find(read) is { } found)
            {
                chosen = found;
                return true;
            }

            Say($"type a number from 1 to {list.Choices.Count}, or {list.LeaveKey} to leave");
        }
    }

    public bool TryChoose<T>(string title, IReadOnlyList<T> items, Func<T, string> label, out T chosen)
    {
        chosen = default!;
        if (items.Count == 0)
        {
            Say($"{title} Nothing to choose");
            return false;
        }

        var choices = items.Select(i => new Choice(label(i))).ToList();
        if (!TryPick(new ChoiceList<Choice>(title, choices) { IsQuestion = true }, out var choice))
            return false;

        chosen = items[choices.FindIndex(c => ReferenceEquals(c, choice))];
        _screen?.Note($"{title} {choice.Label}");
        return true;
    }

    // a number in [min, max]; an empty answer takes the default when there is one
    public bool TryNumber(string label, double min, double max, double? defaultValue, out double value)
    {
        value = 0;
        var hint = defaultValue is null ? $"{min}-{max}" : $"{min}-{max}, Enter = {defaultValue}";
        string? problem = null;
        while (true)
        {
            var read = Ask(label, hint, problem);
            if (read is null)
                return false;

            if (read.Length == 0 && defaultValue is not null)
            {
                value = defaultValue.Value;
                break;
            }

            if (double.TryParse(read, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max)
                break;

            problem = $"type a number from {min} to {max}";
        }

        _screen?.Note($"{label} {value}");
        return true;
    }

    // any text; an empty answer takes the default when there is one
    public bool TryText(string label, string? defaultValue, out string value)
    {
        value = "";
        while (true)
        {
            var read = Ask(label, defaultValue is null ? null : $"Enter = {defaultValue}", null);
            if (read is null)
                return false;

            if (read.Length > 0 || defaultValue is not null)
            {
                value = read.Length > 0 ? read : defaultValue!;
                _screen?.Note($"{label} {value}");
                return true;
            }
        }
    }

    // null when the user went back or the input ended
    private string? Ask(string label, string? hint, string? problem)
    {
        if (_keys is not null)
            return _keys.ReadText(label, hint, problem);

        if (problem is not null)
            Say(problem);
        return ReadLine(hint is null ? label : $"{label} ({hint})");
    }

    private string? ReadLine(string label)
    {
        _output.Write($"{label}: ");
        // windows powershell 5.1 puts a bom before the input it pipes to a process
        return _input.ReadLine()?.TrimStart('\uFEFF').Trim();
    }
}

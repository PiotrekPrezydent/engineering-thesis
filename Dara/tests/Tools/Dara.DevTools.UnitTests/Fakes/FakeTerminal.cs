using System.Text.RegularExpressions;
using Dara.DevTools.Interaction;
using Dara.DevTools.Interaction.Screens;

namespace Dara.DevTools.UnitTests.Fakes;

// a terminal where somebody presses the keys of a test ("Down Enter", other words are typed); after the last key the
// input ends, which leaves every menu
public sealed class FakeTerminal
{
    public const string OpenPage = "\u001b[?1049h";

    private const string Home = "\u001b[H";

    private readonly Queue<ConsoleKeyInfo> _keys;
    private readonly StringWriter _output = new();

    public FakeTerminal(string keys)
    {
        _keys = new Queue<ConsoleKeyInfo>(keys.Split(' ').SelectMany(Press));
        Prompt = new Prompt(new Screen(_output, ReadKey, () => (100, 30)));
    }

    public Prompt Prompt { get; }
    public string Output => _output.ToString();

    // the last picture without its colors
    public string Picture => Regex.Replace(Output[Output.LastIndexOf(Home, StringComparison.Ordinal)..], "\u001b\\[[0-9;?]*[A-Za-z]", "");

    // runs while the terminal waits for its first key
    public Action? WhileWaiting { get; set; }

    private ConsoleKeyInfo? ReadKey()
    {
        WhileWaiting?.Invoke();
        WhileWaiting = null;
        return _keys.TryDequeue(out var key) ? key : null;
    }

    private static IEnumerable<ConsoleKeyInfo> Press(string word)
    {
        return word switch
        {
            "Up" => [new ConsoleKeyInfo('\0', ConsoleKey.UpArrow, false, false, false)],
            "Down" => [new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false)],
            "Enter" => [new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)],
            "Esc" => [new ConsoleKeyInfo('\u001b', ConsoleKey.Escape, false, false, false)],
            "Backspace" => [new ConsoleKeyInfo('\b', ConsoleKey.Backspace, false, false, false)],
            _ => word.Select(c => new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false))
        };
    }
}

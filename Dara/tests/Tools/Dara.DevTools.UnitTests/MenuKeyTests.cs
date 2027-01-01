using Dara.DevTools.Interaction;
using Dara.DevTools.UnitTests.Fakes;

namespace Dara.DevTools.UnitTests;

public class MenuKeyTests
{
    private const string Message = "the lamps are on";

    private readonly List<string> _called = [];

    // start, plugins and the submenu tools with status; Quit is the last row
    [Theory]
    [InlineData("Enter", "start")]
    [InlineData("Down Enter", "plugins")]
    [InlineData("Down Down Up Enter", "plugins")]
    [InlineData("2 Enter", "plugins")]
    [InlineData("PLUGINS Enter", "plugins")]
    [InlineData("status Enter", "status")]
    [InlineData("Down Down Enter Enter", "status")]
    [InlineData("tools Enter Esc 1 Enter", "start")]
    [InlineData("tools Enter Backspace 1 Enter", "start")]
    [InlineData("unknown Enter Enter", "start")]
    [InlineData("plug Esc Enter", "start")]
    [InlineData("22 Backspace Enter", "plugins")]
    [InlineData("Up Enter Enter", null)]
    [InlineData("q Enter Enter", null)]
    public async Task KeysChooseAnItem(string keys, string? command)
    {
        await RunAsync(new FakeTerminal(keys));

        Assert.Equal(command is null ? [] : [command], _called);
    }

    // leaving the main menu stops the parts
    [Theory]
    [InlineData("Esc")]
    [InlineData("Backspace")]
    public async Task GoingBackInTheMainMenuOnlySelectsQuit(string key)
    {
        var terminal = new FakeTerminal($"{key} Down Enter");

        await RunAsync(terminal);

        Assert.Equal(["start"], _called);
    }

    [Fact]
    public async Task MenuCoversTheOutputOfAnActionOnlyAfterAKey()
    {
        var terminal = new FakeTerminal("Down Enter");

        await RunAsync(terminal);

        var message = terminal.Output.IndexOf(Message, StringComparison.Ordinal);
        var question = terminal.Output.IndexOf("Press any key", StringComparison.Ordinal);
        Assert.InRange(question, message + 1, terminal.Output.LastIndexOf(FakeTerminal.OpenPage, StringComparison.Ordinal));
    }

    [Fact]
    public async Task MessageIsShownOnTheMenuThatWaitsForAKey()
    {
        var terminal = new FakeTerminal("Down");
        terminal.WhileWaiting = () => terminal.Prompt.Say(Message);

        await RunAsync(terminal);

        Assert.Contains(Message, terminal.Picture);
        Assert.Contains("►  2  Plugins", terminal.Picture);
    }

    private Task RunAsync(FakeTerminal terminal)
    {
        IReadOnlyList<MenuItem> items =
        [
            new MenuItem("start", "Start", () => Record("start")),
            new MenuItem("plugins", "Plugins", () =>
            {
                terminal.Prompt.Say(Message);
                return Record("plugins");
            }),
            new MenuItem("tools", "Tools", [new MenuItem("status", "Status", () => Record("status"))])
        ];
        return new Menu("Test", terminal.Prompt, () => items, isMain: true).RunAsync();
    }

    private Task Record(string command)
    {
        _called.Add(command);
        return Task.CompletedTask;
    }
}

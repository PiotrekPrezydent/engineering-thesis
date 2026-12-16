using Dara.DevTools.Interaction;

namespace Dara.DevTools.UnitTests;

public class MenuTests
{
    [Theory]
    [InlineData("2")]
    [InlineData("plugins")]
    [InlineData("PLUGINS")]
    public void ItemIsFoundByNumberOrCommand(string read)
    {
        var items = Items(new List<string>());

        Assert.Equal("plugins", Menu.Find(items, read)?.Command);
    }

    [Fact]
    public async Task ActionsRunUntilTheMenuIsLeftAndAFailureDoesNotStopIt()
    {
        var called = new List<string>();
        var output = new StringWriter();
        var prompt = new Prompt(new StringReader($"1{System.Environment.NewLine}fail{System.Environment.NewLine}plugins{System.Environment.NewLine}0"), output);

        await new Menu("Test", prompt, () => Items(called)).RunAsync();

        Assert.Equal(["start-server", "plugins"], called);
        Assert.Contains("fail failed: InvalidOperationException: broken", output.ToString());
    }

    private static IReadOnlyList<MenuItem> Items(List<string> called)
    {
        return
        [
            new MenuItem("start-server", "Start the server", () => Record(called, "start-server")),
            new MenuItem("plugins", "Plugins", () => Record(called, "plugins")),
            new MenuItem("fail", "Fails", () => throw new InvalidOperationException("broken"))
        ];
    }

    private static Task Record(List<string> called, string command)
    {
        called.Add(command);
        return Task.CompletedTask;
    }
}

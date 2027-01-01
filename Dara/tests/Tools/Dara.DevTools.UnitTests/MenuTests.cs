using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;

namespace Dara.DevTools.UnitTests;

public class MenuTests
{
    [Theory]
    [InlineData("1", "start-server")]
    [InlineData("3", "fail")]
    [InlineData("plugins", "plugins")]
    [InlineData("PLUGINS", "plugins")]
    [InlineData("0", null)]
    [InlineData("4", null)]
    [InlineData("plug", null)]
    public void ItemIsFoundByNumberOrCommand(string read, string? command)
    {
        Assert.Equal(command, new ChoiceList<MenuItem>("Test", Items([])).Find(read)?.Command);
    }

    [Fact]
    public async Task ActionsRunUntilTheMenuIsLeft()
    {
        var called = new List<string>();

        await Run(called, answers: ["1", "plugins", "0", "1"]);

        Assert.Equal(["start-server", "plugins"], called);
    }

    [Fact]
    public async Task FailedActionIsToldAndTheMenuGoesOn()
    {
        var called = new List<string>();

        var output = await Run(called, answers: ["fail", "plugins", "0"]);

        Assert.Equal(["plugins"], called);
        Assert.Contains(Failure, output);
    }

    [Fact]
    public async Task SecretInTheMessageOfAFailureIsHidden()
    {
        var output = await Run([], answers: ["fail", "0"], new SecretRedactor([Failure]).Redact);

        Assert.DoesNotContain(Failure, output);
        Assert.Contains(SecretRedactor.Mask, output);
    }

    private const string Failure = "no-lamp-in-the-hall";

    private static async Task<string> Run(List<string> called, string[] answers, Func<string, string>? redact = null)
    {
        var output = new StringWriter();
        var prompt = new Prompt(new StringReader(string.Join(System.Environment.NewLine, answers)), output);
        await new Menu("Test", prompt, () => Items(called), redact: redact).RunAsync();
        return output.ToString();
    }

    private static IReadOnlyList<MenuItem> Items(List<string> called)
    {
        return
        [
            new MenuItem("start-server", "Start the server", () => Record(called, "start-server")),
            new MenuItem("plugins", "Plugins", () => Record(called, "plugins")),
            new MenuItem("fail", "Fails", () => throw new InvalidOperationException(Failure))
        ];
    }

    private static Task Record(List<string> called, string command)
    {
        called.Add(command);
        return Task.CompletedTask;
    }
}

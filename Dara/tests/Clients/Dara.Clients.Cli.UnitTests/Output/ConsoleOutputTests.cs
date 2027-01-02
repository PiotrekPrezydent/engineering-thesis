using Dara.Clients.Cli.Output;

namespace Dara.Clients.Cli.UnitTests.Output;

// the texts of prompts, plans and results come from other people, models and plugins
public class ConsoleOutputTests
{
    private readonly StringWriter _written = new();
    private readonly ConsoleOutput _output;

    public ConsoleOutputTests()
    {
        _output = new ConsoleOutput(_written, _written);
    }

    // escape and its one-character form, backspace, bell, and the marks that turn a text around
    [Theory]
    [InlineData("\u001b[2K", "\\u001b[2K")]
    [InlineData("\u009b2K", "\\u009b2K")]
    [InlineData("on\b\boff", "on\\u0008\\u0008off")]
    [InlineData("\a", "\\u0007")]
    [InlineData("\u202eoff", "\\u202eoff")]
    [InlineData("\u2066off", "\\u2066off")]
    public void CharacterThatCouldHideATextIsWrittenAsItsCode(string text, string shown)
    {
        _output.Line(text);
        _output.Error(text);
        _output.ShowPrompt(text);

        Assert.Equal([shown, shown, shown], Lines());
    }

    // a carriage return alone would write the next text over this one, and a line without the mark could look like a line of
    // the console: an answer of a model as another step of the plan
    [Fact]
    public void NextLinesOfATextGetAMark()
    {
        _output.Lines(["first\nsecond\r\nthird\rfourth\tzażółć 💡", "fifth"]);

        Assert.Equal(["first", "  | second", "  | third", "  | fourth\tzażółć 💡", "fifth"], Lines());
    }

    // a value with a line of its own would look like another row
    [Fact]
    public void ValueStaysInItsRowOfATable()
    {
        _output.Table("nothing", ["id", "prompt", "status"], [["1", "light\n2  off", "Rejected"], ["2", "x", "Completed"]]);

        Assert.Equal(["id  prompt        status", "1   light 2  off  Rejected", "2   x             Completed"], Lines());
    }

    [Fact]
    public void LineWrittenWhileTheShellWaitsGoesAboveThePrompt()
    {
        _output.ShowPrompt("dara> ");
        _output.Line("connected");

        Assert.Equal(["dara> ", "connected", "dara> "], Lines());
    }

    private string[] Lines()
    {
        return _written.ToString().TrimEnd('\r', '\n').Split(Environment.NewLine);
    }
}

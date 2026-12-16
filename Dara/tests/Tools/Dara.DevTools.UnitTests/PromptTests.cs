using Dara.DevTools.Interaction;

namespace Dara.DevTools.UnitTests;

public class PromptTests
{
    private readonly StringWriter _output = new();

    [Fact]
    public void NumberChoosesItsItem()
    {
        var chosen = Prompt("2").TryChoose("Plugin", ["Lights", "Music"], p => p, out var plugin);

        Assert.True(chosen);
        Assert.Equal("Music", plugin);
        Assert.Contains("  1. Lights", _output.ToString());
    }

    [Fact]
    public void WrongAnswerIsAskedAgain()
    {
        var chosen = Prompt("7", "x", "1").TryChoose("Plugin", ["Lights", "Music"], p => p, out var plugin);

        Assert.True(chosen);
        Assert.Equal("Lights", plugin);
        Assert.Contains("type a number from 1 to 2", _output.ToString());
    }

    [Theory]
    [InlineData("0")]
    [InlineData(null)]
    public void ZeroOrEndOfInputGoesBack(string? answer)
    {
        var prompt = answer is null ? Prompt() : Prompt(answer);

        Assert.False(prompt.TryChoose<string>("Plugin", ["Lights"], p => p, out _));
    }

    [Fact]
    public void NumberOutsideTheRangeIsAskedAgain()
    {
        Assert.True(Prompt("101", "40").TryNumber("percent", 1, 100, null, out var value));
        Assert.Equal(40, value);
    }

    [Fact]
    public void EnterKeepsTheDefault()
    {
        // an empty line, not the end of the input
        Assert.True(Prompt("", "").TryNumber("percent", 1, 100, 50, out var number));
        Assert.Equal(50, number);
        Assert.True(Prompt("", "").TryText("name", "new-1", out var text));
        Assert.Equal("new-1", text);
    }

    private Prompt Prompt(params string[] lines)
    {
        return new Prompt(new StringReader(string.Join(System.Environment.NewLine, lines)), _output);
    }
}

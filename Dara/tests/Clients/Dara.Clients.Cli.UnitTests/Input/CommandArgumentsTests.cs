using Dara.Clients.Cli.Input;

namespace Dara.Clients.Cli.UnitTests.Input;

public class CommandArgumentsTests
{
    [Fact]
    public void OptionsMayStandAnywhereAroundTheOtherWords()
    {
        var arguments = Words("--yes", "lamp", "--limit=5", "desk", "--name", "My lamp");

        Assert.True(arguments.Flag("yes"));
        Assert.Equal(5, arguments.Int("limit"));
        Assert.Equal("My lamp", arguments.Option("name"));
        Assert.Equal("lamp", arguments.RequiredText("plugin"));
        Assert.Equal("desk", arguments.RequiredText("place"));
        arguments.End();
    }

    // a mistyped option must not become a part of what the command does
    [Fact]
    public void UnknownOptionIsRefused()
    {
        Assert.Contains("--forse", Assert.Throws<CommandUsageException>(() => Words("--forse", "lamp").RequiredText("plugin")).Message);
    }

    [Fact]
    public void WordTheCommandDoesNotTakeIsRefused()
    {
        var arguments = Words("lamp", "desk");
        arguments.RequiredText("plugin");

        Assert.Contains("desk", Assert.Throws<CommandUsageException>(arguments.End).Message);
    }

    [Fact]
    public void MissingAndWrongValuesAreRefused()
    {
        Assert.Throws<CommandUsageException>(() => Words().RequiredText("plugin"));
        Assert.Throws<CommandUsageException>(() => Words("lamp").RequiredGuid("installation"));
        Assert.Throws<CommandUsageException>(() => Words("--limit", "0").Int("limit"));
        Assert.Throws<CommandUsageException>(() => Words("--limit").Int("limit"));
        Assert.Throws<CommandUsageException>(() => Words("--yes=no").Flag("yes"));
    }

    [Fact]
    public void RestOfTheLineKeepsWordsThatLookLikeOptions()
    {
        var arguments = Words("run", "it", "with", "--force");
        Assert.Equal("run", arguments.RequiredText("group"));

        Assert.Equal("it with --force", arguments.Rest("text"));
    }

    private static CommandArguments Words(params string[] words) => new(words);
}

using Dara.Clients.Cli.Input;

namespace Dara.Clients.Cli.UnitTests.Input;

public class CommandLineTokenizerTests
{
    [Fact]
    public void JsonInSingleQuotesIsOneWordAsItWasTyped()
    {
        Assert.Equal(["installation", "set", """{"room": "a 101"}"""],
            CommandLineTokenizer.Split("""installation  set '{"room": "a 101"}' """));
    }

    [Theory]
    [InlineData("""say "good morning" now""", "say|good morning|now")]
    [InlineData("""say "a \"b\" c" """, "say|a \"b\" c")]
    [InlineData("""rename --name="My lamp" x""", "rename|--name=My lamp|x")]
    [InlineData("""rename "" x""", "rename||x")]
    public void WordsInQuotesStayOneWord(string line, string words)
    {
        Assert.Equal(words.Split('|'), CommandLineTokenizer.Split(line));
    }

    // the text of a message is typed without quotes
    [Fact]
    public void QuoteInsideAWordIsALetter()
    {
        Assert.Equal(["send", "what's", "a", "6\"", "pipe"], CommandLineTokenizer.Split("send what's a 6\" pipe"));
    }

    [Theory]
    [InlineData("send 'good morning")]
    [InlineData("send \"good morning")]
    public void QuoteThatIsNotClosedIsRefused(string line)
    {
        Assert.Throws<CommandUsageException>(() => CommandLineTokenizer.Split(line));
    }
}

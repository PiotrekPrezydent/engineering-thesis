using Dara.Clients.Cli.Startup;

namespace Dara.Clients.Cli.UnitTests.Startup;

public class LaunchOptionsTests
{
    // the tokens and the plugins must not go as plain text to another computer unless the user accepts it
    [Fact]
    public void PlainHttpToAnotherComputerNeedsTheConsentOfTheUser()
    {
        Assert.Contains("--allow-http", Refusal("--server", "http://192.168.1.20:5273"));

        Assert.True(Parse(["--server", "http://192.168.1.20:5273", "--allow-http"]).AllowHttp);
        Assert.False(Parse(["--server", "http://127.0.0.1:5273"]).AllowHttp);
        Assert.False(Parse(["--server=https://dara.example.org"]).AllowHttp);
    }

    // Windows PowerShell puts a byte order mark before what it pipes
    [Theory]
    [InlineData("ABCD-1234")]
    [InlineData("\uFEFFABCD-1234 ")]
    public void CodeGivenAsADashComesFromTheInput(string line)
    {
        Assert.Equal("ABCD-1234", Parse(["--login-code", "-"], line).LoginCode);
    }

    [Theory]
    [InlineData("--login-code", "-")]
    [InlineData("--login-code=")]
    [InlineData("--instance", "../other")]
    [InlineData("--server", "ftp://127.0.0.1")]
    [InlineData("--log-level", "9")]
    [InlineData("--name")]
    [InlineData("--isolated-console", "--no-isolated-console")]
    [InlineData("--verbos")]
    public void WrongArgumentsAreRefusedWithAReason(params string[] arguments)
    {
        Assert.NotEmpty(Refusal(arguments));
    }

    private static LaunchOptions Parse(string[] arguments, string input = "")
    {
        Assert.True(LaunchOptions.TryParse(arguments, new StringReader(input), out var options, out var error), error);
        return options!;
    }

    private static string Refusal(params string[] arguments)
    {
        Assert.False(LaunchOptions.TryParse(arguments, new StringReader(""), out _, out var error));
        return error!;
    }
}

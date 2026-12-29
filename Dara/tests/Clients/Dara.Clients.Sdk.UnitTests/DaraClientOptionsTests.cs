using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Sdk.UnitTests;

public class DaraClientOptionsTests
{
    [Theory]
    [InlineData("default")]
    [InlineData("bob-laptop")]
    [InlineData("Room_101")]
    public void InstanceGetsItsOwnFolderUnderLocalAppData(string instance)
    {
        var options = DaraClientOptions.ForInstance(instance);

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dara", instance);
        Assert.Equal(expected, options.DataFolder);
        Assert.Equal(DaraClientOptions.DefaultServerUrl, options.ServerUrl);
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("with space")]
    [InlineData("C:")]
    public void NameThatIsNotAPlainFolderNameIsRefused(string instance)
    {
        Assert.False(DaraClientOptions.IsValidInstanceName(instance));
        Assert.Throws<ArgumentException>(() => DaraClientOptions.InstanceFolder(instance));
    }

    [Fact]
    public void NameLongerThan64IsRefused()
    {
        Assert.True(DaraClientOptions.IsValidInstanceName(new string('a', 64)));
        Assert.False(DaraClientOptions.IsValidInstanceName(new string('a', 65)));
    }

    // the tokens and the files of the plugins must not go as plain text over a network
    [Theory]
    [InlineData("http://192.168.1.20:5273")]
    [InlineData("http://dara.example")]
    [InlineData("http://localhost.dara.example")]
    public void PlainHttpToAnotherComputerNeedsTheConsentOfTheApp(string server)
    {
        var options = new DaraClientOptions(new Uri(server), Path.Combine(Path.GetTempPath(), "dara-never-created"));

        Assert.Throws<ArgumentException>(() => new DaraClient(options));

        Assert.False(Directory.Exists(options.DataFolder));
    }

    [Theory]
    [InlineData("https://dara.example")]
    [InlineData("http://127.0.0.1:5273")]
    [InlineData("http://[::1]:5273")]
    [InlineData("http://localhost:5273")]
    public void HttpsAndThisComputerAreSecure(string server)
    {
        Assert.True(DaraClientOptions.IsSecure(new Uri(server)));
    }
}

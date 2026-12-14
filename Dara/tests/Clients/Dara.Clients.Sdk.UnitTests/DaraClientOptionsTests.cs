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
}

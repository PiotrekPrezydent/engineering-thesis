using Dara.DevTools.Clients;

namespace Dara.DevTools.UnitTests;

public class ClientTests
{
    [Theory]
    [InlineData("Bob-Phone", "dt-Bob-Phone")]
    [InlineData("Room 101 / pc", "dt-Room101pc")]
    [InlineData("..", "dt-client")]
    public void InstanceNameIsAPlainFolderNameWithThePrefix(string name, string instance)
    {
        Assert.Equal(instance, ClientInstance.InstanceName(name));
    }

    [Fact]
    public void InstanceNameHasAtMost64Characters()
    {
        Assert.Equal(64, ClientInstance.InstanceName(new string('a', 100)).Length);
    }

    [Fact]
    public void CookieHeaderKeepsOnlyTheNameAndValueOfEachCookie()
    {
        var header = PanelApi.CookieHeader(["dara.account=abc; path=/; secure; httponly", "other=1; samesite=strict"]);

        Assert.Equal("dara.account=abc; other=1", header);
    }
}

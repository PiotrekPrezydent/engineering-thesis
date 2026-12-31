using Dara.DevTools.Clients;
using Dara.DevTools.Parts.Clients;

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

    // the window of the instance dt-phone: "yes, it runs already" would be wrong for anybody else
    [Theory]
    [InlineData("alice", "phone", false, null)]
    [InlineData("bob", "phone", false, "phone of alice")]
    [InlineData("alice", "ph.one", false, "phone of alice")]
    [InlineData("alice", "phone", true, "phone of alice")]
    public void RunningWindowIsTheClientOnlyWithTheSameAccountAndName(string account, string name, bool isNew, string? conflict)
    {
        var running = new CliClientPart("alice", "phone").Details();

        var client = new CliClientPart(account, name, isNew);

        Assert.Equal("dt-phone", client.Instance);
        Assert.Equal(conflict, client.ConflictWith(running));
    }

    [Fact]
    public void CookieHeaderKeepsOnlyTheNameAndValueOfEachCookie()
    {
        var header = PanelApi.CookieHeader(["dara.account=abc; path=/; secure; httponly", "other=1; samesite=strict"]);

        Assert.Equal("dara.account=abc; other=1", header);
    }
}

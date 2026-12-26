using Dara.MigrationService.Persistence;

namespace Dara.Database.IntegrationTests;

// dropping the databases and seeding known passwords is allowed only on a server of this computer
public class LocalServerTests
{
    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1,1433")]
    [InlineData("tcp:LOCALHOST,1433")]
    [InlineData("::1")]
    [InlineData(".")]
    [InlineData(@".\SQLEXPRESS")]
    [InlineData(@"(localdb)\MSSQLLocalDB")]
    public void ServerOfThisComputerIsLocal(string dataSource)
    {
        Assert.True(LocalServer.Is(dataSource));
    }

    [Theory]
    [InlineData("sql.example.com")]
    [InlineData("tcp:10.0.0.5,1433")]
    [InlineData("localhost.example.com")]
    [InlineData(@"db\localhost")]
    [InlineData("db,127")]
    [InlineData("")]
    public void OtherServersAreNotLocal(string dataSource)
    {
        Assert.False(LocalServer.Is(dataSource));
    }
}

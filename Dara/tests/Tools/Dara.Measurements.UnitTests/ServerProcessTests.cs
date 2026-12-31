using Dara.Measurements.Servers;

namespace Dara.Measurements.UnitTests;

public class ServerProcessTests
{
    [Theory]
    [InlineData("Modules__Groups__Messaging__Workers", false)]
    [InlineData("ConnectionStrings__Dara", false)]
    [InlineData("ASPNETCORE_ENVIRONMENT", false)]
    [InlineData("DOTNET_gcServer", false)]
    [InlineData(SqlServer.Variable, false)]
    [InlineData("DOTNET_ROOT", true)]
    [InlineData("PATH", true)]
    public void SettingsOfTheShellDoNotReachAServer(string name, bool stays)
    {
        var environment = new Dictionary<string, string?> { [name] = "1" };

        ServerProcess.RemoveSettings(environment);

        Assert.Equal(stays, environment.ContainsKey(name));
    }
}

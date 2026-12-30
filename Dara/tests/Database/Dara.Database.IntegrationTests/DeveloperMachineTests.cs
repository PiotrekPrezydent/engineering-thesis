using Dara.MigrationService;
using Microsoft.Data.SqlClient;

namespace Dara.Database.IntegrationTests;

// a wrong setting must not drop the databases of a real server or add an account with a known password to them
public class DeveloperMachineTests
{
    private const string ThisComputer = @"(localdb)\MSSQLLocalDB";
    private const string AnotherComputer = "sql.example.com";

    [Theory]
    [InlineData("--reset")]
    [InlineData("--seed", "dev")]
    public void DangerousRunIsRefusedOutsideTheMachineOfADeveloper(params string[] args)
    {
        Assert.Null(RefusalOf(args, "Development", ThisComputer));

        Assert.Contains("Production", RefusalOf(args, "Production", ThisComputer));
        // one database on another server is enough
        Assert.Contains(AnotherComputer, RefusalOf(args, "Development", ThisComputer, AnotherComputer));
        Assert.Null(RefusalOf([.. args, "--force"], "Production", AnotherComputer));
    }

    [Fact]
    public void MigrationAloneRunsEverywhere()
    {
        Assert.Null(RefusalOf([], "Production", AnotherComputer));
    }

    private static string? RefusalOf(string[] args, string environment, params string[] servers)
    {
        var run = RunArguments.Parse(args, out _)!;
        return DeveloperMachine.RefusalOf(run, environment, servers.Select(s => new SqlConnection($"Server={s};Database=Dara_Groups")));
    }
}

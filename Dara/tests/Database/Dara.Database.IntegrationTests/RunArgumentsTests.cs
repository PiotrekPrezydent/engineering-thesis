using Dara.MigrationService;

namespace Dara.Database.IntegrationTests;

// a run with a typing mistake must not end with the code 0 after doing something else
public class RunArgumentsTests
{
    [Theory]
    [InlineData("No option --seed ", "--seed=dev")]
    [InlineData("No option --sed ", "--sed", "dev")]
    [InlineData("No option --rest ", "--rest")]
    [InlineData("stands without its option", "dev")]
    [InlineData("--Storage:ApiKeys:0 needs a value", "--Storage:ApiKeys:0")]
    public void UnknownArgumentIsRefused(string expected, params string[] args)
    {
        Assert.Null(RunArguments.Parse(args, out var problem));
        Assert.Contains(expected, problem);
    }

    [Fact]
    public void RefusalDoesNotRepeatTheValue()
    {
        Assert.Null(RunArguments.Parse(["--ServerAdminPassword=secret-value"], out var problem));
        Assert.DoesNotContain("secret-value", problem);

        Assert.Null(RunArguments.Parse(["secret-value"], out problem));
        Assert.DoesNotContain("secret-value", problem);
    }

    [Fact]
    public void SettingsAndTheEnvironmentGoToTheHost()
    {
        string[] settings = ["--Storage:DefaultServer:Url", "http://files.test/plugins", "--Seed:Accounts:Password=other", "--environment", "Production"];

        var run = RunArguments.Parse(["--reset", .. settings, "--seed", "dev"], out var problem);

        Assert.Null(problem);
        Assert.True(run!.Reset);
        Assert.Equal("dev", run.SeedName);
        Assert.Equal(settings, run.HostArguments);
    }
}

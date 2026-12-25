using Dara.DevTools.Environment;

namespace Dara.DevTools.UnitTests;

public class EnvironmentCheckTests
{
    private const string Key = "0123456789abcdef0123456789abcdef";
    private static readonly string[] Database = ["ConnectionStrings__Dara=Server=127.0.0.1,1433"];

    // sql-server, migrations with the seed dev and the api
    private static readonly EnvRequirement[] Required =
    [
        new(EnvFileId.Compose, EnvKeys.SaPassword),
        new(EnvFileId.Server, EnvKeys.JwtSigningKey),
        new(EnvFileId.Server, EnvKeys.ConnectionString),
        new(EnvFileId.Migrations, EnvKeys.AccountsPassword)
    ];

    [Fact]
    public void MissingEnvBlocksWithTheSetupScript()
    {
        var missing = EnvFile.Read(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), ".env"), "Dara/src/.env");
        var env = new EnvFileSet(EnvFile.Parse(["MSSQL_SA_PASSWORD=Secret123"]), missing, EnvFile.Parse(["Seed__Accounts__Password=password1"]));

        var finding = Assert.Single(EnvironmentCheck.CheckEnv(env, Required));

        Assert.True(finding.Blocks);
        Assert.Equal(EnvironmentCheck.SetupFix, finding.Fix);
    }

    [Fact]
    public void ReadyEnvBlocksNothing()
    {
        Assert.Empty(EnvironmentCheck.CheckEnv(Env("MSSQL_SA_PASSWORD=Secret123", $"Jwt__SigningKey={Key}", "Seed__Accounts__Password=password1"), Required));
    }

    [Theory]
    [InlineData("Jwt__SigningKey=short", "Seed__Accounts__Password=password1")]
    [InlineData("Jwt__SigningKey=" + Key, "Seed__Accounts__Password=")]
    [InlineData("Jwt__SigningKey=" + Key, "Seed__Accounts__Password=1234567")]
    public void ShortSecretsBlock(string key, string password)
    {
        var findings = EnvironmentCheck.CheckEnv(Env("MSSQL_SA_PASSWORD=Secret123", key, password), Required);

        Assert.True(Assert.Single(findings).Blocks);
    }

    [Theory]
    [InlineData("MSSQL_SA_PASSWORD=", "ConnectionStrings__Dara=Server=127.0.0.1,1433")]
    [InlineData("MSSQL_SA_PASSWORD=Secret123", "ConnectionStrings__Dara=")]
    public void AnEmptyServerBlocks(string saPassword, string server)
    {
        var env = new EnvFileSet(EnvFile.Parse([saPassword]), EnvFile.Parse([$"Jwt__SigningKey={Key}", server]),
            EnvFile.Parse(["Seed__Accounts__Password=password1"]));

        Assert.Equal(EnvironmentCheck.SetupFix, Assert.Single(EnvironmentCheck.CheckEnv(env, Required)).Fix);
    }

    [Fact]
    public void EnvFileSkipsCommentsKeepsTheLastValueAndEqualsSignsInValues()
    {
        var env = EnvFile.Parse(["# comment", "", "A = 1", "a=2", "A=", "B=x=y"]);

        Assert.Equal("2", env.Get("A"));
        Assert.Equal("x=y", env.Get("B"));
        Assert.Equal(2, env.Keys.Count);
    }

    // the line of Dara/.env, the lines of Dara/src/.env with the database, the line of the .env of the seed
    private static EnvFileSet Env(string compose, string server, string migrations)
    {
        return new EnvFileSet(EnvFile.Parse([compose]), EnvFile.Parse([server, .. Database]), EnvFile.Parse([migrations]));
    }
}

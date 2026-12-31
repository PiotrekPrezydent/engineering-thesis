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

    // a key of its own: a variable of this process or computer would stand in for the one of a missing file
    [Fact]
    public void MissingEnvBlocksWithTheSetupScript()
    {
        var key = $"DARA_TEST_{Guid.NewGuid():N}";
        var missing = EnvFile.Read(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), ".env"), "Dara/src/.env");
        var env = new EnvFileSet(EnvFile.Parse([]), missing, EnvFile.Parse([]));

        var finding = Assert.Single(EnvironmentCheck.CheckEnv(env, [new EnvRequirement(EnvFileId.Server, key)]));

        Assert.True(finding.Blocks);
        Assert.Contains("Dara/src/.env not found", finding.Problem);
        Assert.Equal(EnvironmentCheck.SetupFix, finding.Fix);
    }

    // the servers read it in the same order
    [Fact]
    public void VariableOfTheProcessWinsOverTheFile()
    {
        var key = $"DARA_TEST_{Guid.NewGuid():N}";
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, [$"{key}=file"]);
            Assert.Equal("file", EnvFile.Read(path, ".env").Get(key));

            System.Environment.SetEnvironmentVariable(key, "process");
            Assert.Equal("process", EnvFile.Read(path, ".env").Get(key));
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(key, null);
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadyEnvBlocksNothing()
    {
        Assert.Empty(EnvironmentCheck.CheckEnv(Env("MSSQL_SA_PASSWORD=Secret123", $"Jwt__SigningKey={Key}", "Seed__Accounts__Password=password1"), Required));
    }

    // the servers take a signing key of 32 bytes or more and a password of 8 to 128 characters
    [Theory]
    [InlineData(32, 8, false)]
    [InlineData(32, 128, false)]
    [InlineData(31, 8, true)]
    [InlineData(32, 7, true)]
    [InlineData(32, 129, true)]
    public void SecretOfALengthTheServersRefuseBlocks(int keyLength, int passwordLength, bool blocks)
    {
        var env = Env("MSSQL_SA_PASSWORD=Secret123", $"Jwt__SigningKey={new string('k', keyLength)}", $"Seed__Accounts__Password={new string('p', passwordLength)}");

        Assert.Equal(blocks ? [true] : [], EnvironmentCheck.CheckEnv(env, Required).Select(f => f.Blocks));
    }

    [Fact]
    public void EmptyPasswordOfTheAccountsBlocks()
    {
        var env = Env("MSSQL_SA_PASSWORD=Secret123", $"Jwt__SigningKey={Key}", "Seed__Accounts__Password=");

        Assert.True(Assert.Single(EnvironmentCheck.CheckEnv(env, Required)).Blocks);
    }

    // compose publishes the database only on 127.0.0.1, and it keeps the password of its first start
    [Theory]
    [InlineData("Server=127.0.0.1,1433;User ID=sa;Password=Secret123", false)]
    [InlineData("Server=127.0.0.1,1433;User ID=sa;Password=Secret124", true)]
    [InlineData("Server=127.0.0.1,1433;User ID=dara;Password=Secret124", false)]
    [InlineData("Server=localhost,1433;User ID=sa;Password=Secret123", true)]
    [InlineData("Data Source=tcp:LOCALHOST,1433;User ID=sa;Password=Secret123", true)]
    public void ConnectionThatCannotReachTheDatabaseOfComposeBlocks(string connection, bool blocks)
    {
        var env = new EnvFileSet(EnvFile.Parse(["MSSQL_SA_PASSWORD=Secret123"]), EnvFile.Parse([$"Jwt__SigningKey={Key}", $"ConnectionStrings__Dara={connection}"]),
            EnvFile.Parse(["Seed__Accounts__Password=password1"]));

        Assert.Equal(blocks ? [true] : [], EnvironmentCheck.CheckEnv(env, Required).Select(f => f.Blocks));
    }

    [Theory]
    [InlineData("MSSQL_SA_PASSWORD=", "ConnectionStrings__Dara=Server=127.0.0.1,1433")]
    [InlineData("MSSQL_SA_PASSWORD=Secret123", "ConnectionStrings__Dara=")]
    public void EmptyServerBlocks(string saPassword, string server)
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

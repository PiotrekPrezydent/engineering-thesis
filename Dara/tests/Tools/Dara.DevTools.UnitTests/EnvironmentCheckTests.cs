using Dara.DevTools.Server;

namespace Dara.DevTools.UnitTests;

public class EnvironmentCheckTests
{
    private const string Key = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void MissingEnvBlocksWithTheSetupScript()
    {
        var finding = Assert.Single(EnvironmentCheck.CheckEnv(null, withSeed: true));

        Assert.True(finding.Blocks);
        Assert.Equal(EnvironmentCheck.SetupFix, finding.Fix);
    }

    [Fact]
    public void ReadyEnvBlocksNothing()
    {
        var env = EnvFile.Parse([$"Jwt__SigningKey={Key}", "Seed__UserPassword=password1", "Seed__AgentApiKey=k"]);

        Assert.Empty(EnvironmentCheck.CheckEnv(env, withSeed: true));
    }

    [Theory]
    [InlineData("Jwt__SigningKey=short", "Seed__UserPassword=password1")]
    [InlineData("Jwt__SigningKey=" + Key, "Seed__UserPassword=")]
    [InlineData("Jwt__SigningKey=" + Key, "Seed__UserPassword=1234567")]
    public void ShortSecretsBlock(string key, string password)
    {
        var findings = EnvironmentCheck.CheckEnv(EnvFile.Parse([key, password, "Seed__AgentApiKey=k"]), withSeed: true);

        Assert.True(Assert.Single(findings).Blocks);
    }

    [Fact]
    public void WithoutTheSeedNoPasswordAndNoAgentKeyIsNeeded()
    {
        Assert.Empty(EnvironmentCheck.CheckEnv(EnvFile.Parse([$"Jwt__SigningKey={Key}"]), withSeed: false));
    }

    [Fact]
    public void WithTheSeedAnEmptyAgentKeyOnlyInforms()
    {
        var findings = EnvironmentCheck.CheckEnv(EnvFile.Parse([$"Jwt__SigningKey={Key}", "Seed__UserPassword=password1"]), withSeed: true);

        Assert.False(Assert.Single(findings).Blocks);
    }

    [Fact]
    public void EnvFileSkipsCommentsKeepsTheFirstValueAndEqualsSignsInValues()
    {
        var env = EnvFile.Parse(["# comment", "", "A = 1", "A=2", "B=x=y"]);

        Assert.Equal("1", env["A"]);
        Assert.Equal("x=y", env["B"]);
        Assert.Equal(2, env.Count);
    }
}

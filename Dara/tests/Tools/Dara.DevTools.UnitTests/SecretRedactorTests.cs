using Dara.DevTools.Environment;

namespace Dara.DevTools.UnitTests;

// everything the tool prints goes through it: logs of the parts, errors, output of commands
public class SecretRedactorTests
{
    private const string Password = "Pass+word1";

    private static readonly SecretRedactor Redactor = SecretRedactor.From(new EnvFileSet(
        EnvFile.Parse([$"MSSQL_SA_PASSWORD={Password}"]),
        EnvFile.Parse(["Jwt__SigningKey=0123456789abcdef", "ConnectionStrings__Dara=Server=127.0.0.1,1433;User ID=sa;Password=Other-word2"]),
        EnvFile.Parse(["ServerAdminLogin=administrator", "Seed__Providers__Gemini__ApiKey=not-a-real-key"])));

    [Theory]
    [InlineData("login with Pass+word1 failed")]
    [InlineData("login with Other-word2 failed")]
    [InlineData("login with 0123456789abcdef failed")]
    [InlineData("login with not-a-real-key failed")]
    [InlineData("login with Server=127.0.0.1,1433;User ID=sa;Password=Other-word2 failed")]
    public void SecretsOfEveryFileAreHidden(string line)
    {
        Assert.Equal("login with *** failed", Redactor.Redact(line));
    }

    [Fact]
    public void SecretWrittenInJsonIsHidden()
    {
        Assert.Equal("""{"password":"***"}""", Redactor.Redact("""{"password":"Pass\u002Bword1"}"""));
    }

    [Fact]
    public void OtherValuesStayReadable()
    {
        Assert.Equal("administrator on 127.0.0.1", Redactor.Redact("administrator on 127.0.0.1"));
    }
}

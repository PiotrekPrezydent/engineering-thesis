using System.Net;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Startup;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.State;
using Dara.Clients.Sdk.UnitTests;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Cli.UnitTests.Startup;

// a server that knows no code and otherwise does not work
public sealed class StartupSignInTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _written = new();
    private readonly LocalServer _server = new(Answer);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // a device started by a script with an old code goes on as before
    [Theory]
    [InlineData("--login-code")]
    [InlineData("--register-code")]
    public async Task RefusedCodeLeavesTheSavedSessionWorking(string codeKey)
    {
        var saved = new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh");
        await new FileClientStateStore(_folder.Path).SaveAsync(saved, Token);
        await using var client = new DaraClient(new DaraClientOptions(_server.Address, _folder.Path));

        Assert.False(await SignInAsync(client, codeKey, "used-code"));

        Assert.Equal(saved.ClientId, client.ClientId);
        Assert.Contains("refused", _written.ToString());
        Assert.Contains($"Signed in from the saved session: account {saved.UserId}, client {saved.ClientId}", _written.ToString());
    }

    [Fact]
    public async Task ConsoleWithoutASessionAndACodeAsksForOne()
    {
        await using var client = new DaraClient(new DaraClientOptions(_server.Address, _folder.Path));

        Assert.True(await SignInAsync(client));

        Assert.Equal($"Sign in: {ProblemPrinter.SignInHint}", _written.ToString().Trim());
    }

    public void Dispose()
    {
        _server.Dispose();
        _folder.Dispose();
    }

    private Task<bool> SignInAsync(DaraClient client, params string[] args)
    {
        Assert.True(LaunchOptions.TryParse(args, TextReader.Null, out var launch, out _));
        var output = new ConsoleOutput(_written, _written);
        return new StartupSignIn(client, output, new ProblemPrinter(output)).RunAsync(launch, Token);
    }

    private static (HttpStatusCode, object?) Answer(string request)
    {
        var code = request switch
        {
            $"POST {AuthRoutes.ClientLogin}" => IdentityErrorCodes.InvalidLoginCode,
            $"POST {AuthRoutes.ClientRegister}" => IdentityErrorCodes.InvalidRegistrationCode,
            _ => null
        };
        return code is null ? (HttpStatusCode.ServiceUnavailable, null) : (HttpStatusCode.Unauthorized, new { code });
    }
}

using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Startup;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.State;
using Dara.Clients.Sdk.UnitTests;
using Dara.Contracts.Errors;
using Dara.Contracts.Identity.Routes;
using Dara.Testing;

namespace Dara.Clients.Cli.UnitTests.Startup;

// a server that knows no code and otherwise does not work
public sealed class StartupSignInTests : IAsyncDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly StringWriter _written = new();
    private readonly LoopbackServer _server = new(Answer);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // a device started by a script with an old code goes on as before
    [Theory]
    [InlineData("--login-code")]
    [InlineData("--register-code")]
    public async Task RefusedCodeLeavesTheSavedSessionWorking(string codeKey)
    {
        var saved = new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh");
        await new FileClientStateStore(_folder.Path).SaveAsync(saved, Token);
        await using var client = NewClient();

        Assert.False(await SignInAsync(client, codeKey, "used-code"));

        Assert.Equal(saved.ClientId, client.ClientId);
        Assert.Contains("refused", _written.ToString());
        Assert.Contains($"Signed in from the saved session: account {saved.UserId}, client {saved.ClientId}", _written.ToString());
    }

    [Fact]
    public async Task ConsoleWithoutASessionAndACodeAsksForOne()
    {
        await using var client = NewClient();

        Assert.True(await SignInAsync(client));

        Assert.Equal($"Sign in: {ProblemPrinter.SignInHint}", _written.ToString().Trim());
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
        _folder.Dispose();
    }

    private DaraClient NewClient() => new(new DaraClientOptions(new Uri($"http://127.0.0.1:{_server.Port}/"), _folder.Path));

    private Task<bool> SignInAsync(DaraClient client, params string[] args)
    {
        Assert.True(LaunchOptions.TryParse(args, TextReader.Null, out var launch, out _));
        var output = new ConsoleOutput(_written, _written);
        return new StartupSignIn(client, output, new ProblemPrinter(output)).RunAsync(launch, Token);
    }

    private static byte[] Answer(string request)
    {
        var code = request.Split(' ')[1] switch
        {
            AuthRoutes.ClientLogin => IdentityErrorCodes.InvalidLoginCode,
            AuthRoutes.ClientRegister => IdentityErrorCodes.InvalidRegistrationCode,
            _ => null
        };
        return code is null
            ? LoopbackServer.Answer("503 Service Unavailable")
            : LoopbackServer.Answer("401 Unauthorized", $$"""{"code":"{{code}}"}""", "Content-Type: application/problem+json\r\n");
    }
}

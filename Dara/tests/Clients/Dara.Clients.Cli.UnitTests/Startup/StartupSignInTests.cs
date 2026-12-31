using System.Net;
using System.Net.Sockets;
using System.Text;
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
    private readonly HttpListener _server = new();
    private readonly Uri _address;

    public StartupSignInTests()
    {
        _address = new Uri($"http://127.0.0.1:{FreePort()}/");
        _server.Prefixes.Add(_address.ToString());
        _server.Start();
        _ = AnswerAsync();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // a device started by a script with an old code goes on as before
    [Theory]
    [InlineData("--login-code")]
    [InlineData("--register-code")]
    public async Task RefusedCodeLeavesTheSavedSessionWorking(string codeKey)
    {
        var saved = new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh");
        await new FileClientStateStore(_folder.Path).SaveAsync(saved, Token);
        await using var client = new DaraClient(new DaraClientOptions(_address, _folder.Path));

        Assert.False(await SignInAsync(client, codeKey, "used-code"));

        Assert.Equal(saved.ClientId, client.ClientId);
        Assert.Contains("refused", _written.ToString());
        Assert.Contains($"Signed in from the saved session: account {saved.UserId}, client {saved.ClientId}", _written.ToString());
    }

    [Fact]
    public async Task ConsoleWithoutASessionAndACodeAsksForOne()
    {
        await using var client = new DaraClient(new DaraClientOptions(_address, _folder.Path));

        Assert.True(await SignInAsync(client));

        Assert.Equal($"Sign in: {ProblemPrinter.SignInHint}", _written.ToString().Trim());
    }

    public void Dispose()
    {
        _server.Close();
        _folder.Dispose();
    }

    private Task<bool> SignInAsync(DaraClient client, params string[] args)
    {
        Assert.True(LaunchOptions.TryParse(args, TextReader.Null, out var launch, out _));
        var output = new ConsoleOutput(_written, _written);
        return new StartupSignIn(client, output, new ProblemPrinter(output)).RunAsync(launch, Token);
    }

    private async Task AnswerAsync()
    {
        while (_server.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _server.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            var code = context.Request.Url!.AbsolutePath switch
            {
                AuthRoutes.ClientLogin => IdentityErrorCodes.InvalidLoginCode,
                AuthRoutes.ClientRegister => IdentityErrorCodes.InvalidRegistrationCode,
                _ => null
            };
            context.Response.StatusCode = (int)(code is null ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Unauthorized);
            context.Response.ContentType = "application/problem+json";
            context.Response.Close(Encoding.UTF8.GetBytes($$"""{ "code": "{{code}}" }"""), willBlock: false);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

using Dara.Clients.Core;
using Dara.Clients.Core.Session;
using Dara.Shared.Common.CLI;

namespace Dara.Clients.Apps.CLI;

// the session and the connection of the client; the codes come from the account panel
public class ClientCommands
{
    private readonly DaraClient _client;

    public ClientCommands(DaraClient client)
    {
        _client = client;
    }

    // a registration code makes this cli a new client of the account (type Pc, the default name); it connects after
    [CLICommand("register")]
    async Task Register(string code)
    {
        Print("Registration", await _client.RegisterAsync(code));
    }

    // a login code for a client registered before; it connects after
    [CLICommand("login")]
    async Task Login(string code)
    {
        Print("Sign-in", await _client.LoginAsync(code));
    }

    [CLICommand("logout")]
    async Task Logout()
    {
        if (!_client.IsSignedIn)
        {
            Console.WriteLine("Not signed in");
            return;
        }

        await _client.LogoutAsync();
        Console.WriteLine("Signed out");
    }

    [CLICommand("connect", "con")]
    async Task Connect()
    {
        if (!_client.IsSignedIn)
        {
            Console.WriteLine("Sign in first: login <code> (the code comes from the account panel)");
            return;
        }

        try
        {
            await _client.ConnectAsync();
        }
        catch (Exception e) when (e is HttpRequestException or InvalidOperationException or IOException)
        {
            Console.WriteLine($"Could not connect: {e.Message}");
        }
    }

    [CLICommand("disconnect", "dis")]
    async Task Disconnect()
    {
        await _client.DisconnectAsync();
    }

    private static void Print(string what, SignInResult result)
    {
        Console.WriteLine(result.Succeeded
            ? $"Signed in, user id {result.UserId}, client id {result.ClientId}"
            : $"{what} refused: {result.Error}");
    }
}

using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Cli.Commands.Session;

// the session and the connection of this client, its status and the client the commands act for; the codes come from
// the account panel
public sealed class SessionCommands(DaraClient client, ActingContext acting, ConsoleOutput output, ProblemPrinter problems)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("register", "register <code>", "makes this console a new client of the account with a registration code, then connects",
            RegisterAsync) { RequiresSession = false },
        new("login", "login <code>", "signs in a client registered before with its login code, then connects", LoginAsync)
            { RequiresSession = false },
        new("logout", "logout", "signs out; the plugins stop, their files stay", LogoutAsync) { RequiresSession = false },
        new("connect", "connect", "connects to the hub now (the client also keeps trying by itself)", ConnectAsync)
            { Aliases = ["con"] },
        new("disconnect", "disconnect", "closes the hub connection until connect", DisconnectAsync)
            { Aliases = ["dis"], RequiresSession = false },
        new("status", "status", "the account, the client, the connection, the plugin mode and the client of as", Status)
            { RequiresSession = false },
        new("as", "as <clientId>|off", "the commands over http act for another client (X-Act-As) or, with off, for this one again",
            ActAsAsync)
    ];

    private async Task RegisterAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var code = arguments.RequiredText("code");
        arguments.End();
        acting.Clear();
        if (!problems.PrintSignIn("Registration", await client.RegisterAsync(code, cancellationToken)))
            throw new CommandFailedException();
    }

    private async Task LoginAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var code = arguments.RequiredText("code");
        arguments.End();
        acting.Clear();
        if (!problems.PrintSignIn("Sign-in", await client.LoginAsync(code, cancellationToken)))
            throw new CommandFailedException();
    }

    // the end of the session is an event, it prints "signed out"
    private async Task LogoutAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        if (!client.IsSignedIn)
        {
            output.Line("not signed in");
            return;
        }

        await client.LogoutAsync(cancellationToken);
    }

    // a failed try is one line, the connection loop goes on in the background
    private async Task ConnectAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        try
        {
            await client.ConnectAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            output.Error($"could not connect: {e.Message}; the client tries again in the background");
            throw new CommandFailedException();
        }
    }

    private async Task DisconnectAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        await client.DisconnectAsync(cancellationToken);
        output.Line("disconnected");
    }

    private Task Status(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        var mode = client.Options.PluginExecution == PluginExecutionMode.IsolatedConsole ? "isolated console" : "in process";
        output.Lines(
        [
            $"server      {client.Options.ServerUrl}",
            $"data        {client.Options.DataFolder}",
            client.IsSignedIn ? $"account     {client.UserId}" : "account     not signed in",
            $"client      {(client.IsSignedIn ? client.ClientId.ToString() : "-")} ({client.Options.Kind})",
            $"connection  {(client.IsConnected ? "connected" : "not connected")}",
            $"plugins     {mode}, {client.Plugins.Count} installation(s)",
            $"as          {acting.ClientId?.ToString() ?? "this client"}"
        ]);
        return Task.CompletedTask;
    }

    // the other client is checked with its own GET /clients/me before it is kept
    private async Task ActAsAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var target = arguments.RequiredText("clientId");
        arguments.End();
        if (string.Equals(target, "off", StringComparison.OrdinalIgnoreCase))
        {
            acting.Clear();
            output.Line("commands act for this client");
            return;
        }

        if (!Guid.TryParse(target, out var clientId))
            throw new CommandUsageException($"<clientId> is not an id: {target}");

        if (clientId == client.ClientId)
        {
            acting.Clear();
            output.Line("commands act for this client");
            return;
        }

        var api = client.Api.ActingAs(clientId);
        var other = await api.Clients.GetMeAsync(cancellationToken);
        acting.Set(api);
        output.Line($"commands act for client {other.Name} {other.ClientId} ({other.Kind}); as off goes back");
    }
}

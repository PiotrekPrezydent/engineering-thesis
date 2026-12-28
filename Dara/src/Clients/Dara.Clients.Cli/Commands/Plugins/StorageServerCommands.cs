using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Contracts.Plugins.Requests;

namespace Dara.Clients.Cli.Commands.Plugins;

// the file servers that keep plugin files; the auth config is a secret, so it is only read from a hidden question
public sealed class StorageServerCommands(DaraClient client, ConsolePrompt prompt, PluginPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("servers", "servers", "the file servers this client may use, the default one included", ListAsync),
        new("server add", "server add <name> <type> <url> [--auth]",
            "registers a file server owned by the account; --auth asks for its auth config", AddAsync),
        new("server show", "server show <serverId>", "one file server", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintServers((await client.Api.StorageServers.ListAsync(cancellationToken)).Items);
    }

    private async Task AddAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var auth = arguments.Flag("auth");
        var name = arguments.RequiredText("name");
        var type = arguments.RequiredText("type");
        var url = arguments.RequiredText("url");
        arguments.End();
        var authConfig = auth ? await prompt.ReadSecretAsync("auth config", cancellationToken) : null;
        var created = await client.Api.StorageServers.RegisterAsync(new RegisterStorageServerRequest(name, type, url, authConfig),
            cancellationToken);
        output.Line($"file server {name} registered: {created.Id}");
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        printer.PrintServer(await client.Api.StorageServers.GetAsync(serverId, cancellationToken));
    }
}

using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Contracts.Plugins.Requests;

namespace Dara.Clients.Cli.Commands.Plugins;

// the file servers that keep plugin files; the auth config is a secret, so it is only read from a hidden question
public sealed class StorageServerCommands(ActingContext acting, ConsolePrompt prompt, PluginPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("servers", "servers", "the file servers this client may use, the default one included", ListAsync),
        new("server add", "server add <name> <type> <url> [--auth]",
            "registers a file server owned by the account; --auth asks for its auth config", AddAsync),
        new("server show", "server show <serverId>", "one file server", ShowAsync),
        new("server change", "server change <serverId> [--name n] [--url u] [--auth]",
            "changes a file server; --auth asks for a new auth config", ChangeAsync),
        new("server scan", "server scan <serverId>", "looks for new plugin files on a file server of the account", ScanAsync),
        new("server scan show", "server scan show <serverId>", "the result of the last scan and the files that cannot be plugins", ShowScanAsync),
        new("server remove", "server remove <serverId> [--yes]", "removes a file server", RemoveAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        printer.PrintServers((await acting.Api.StorageServers.ListAsync(cancellationToken)).Items);
    }

    private async Task AddAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var auth = arguments.Flag("auth");
        var name = arguments.RequiredText("name");
        var type = arguments.RequiredText("type");
        var url = arguments.RequiredText("url");
        arguments.End();
        var authConfig = auth ? await prompt.ReadSecretAsync("auth config", cancellationToken) : null;
        var created = await acting.Api.StorageServers.RegisterAsync(new RegisterStorageServerRequest(name, type, url, authConfig),
            cancellationToken);
        output.Line($"file server {name} registered: {created.Id}");
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        printer.PrintServer(await acting.Api.StorageServers.GetAsync(serverId, cancellationToken));
    }

    private async Task ChangeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var name = arguments.Option("name");
        var url = arguments.Option("url");
        var auth = arguments.Flag("auth");
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        if (name is null && url is null && !auth)
            throw new CommandUsageException("nothing to change: give --name, --url or --auth");

        var authConfig = auth ? await prompt.ReadSecretAsync("auth config", cancellationToken) : null;
        await acting.Api.StorageServers.ChangeAsync(serverId, new ChangeStorageServerRequest(name, url, authConfig), cancellationToken);
        output.Line($"file server {serverId} changed");
    }

    private async Task ScanAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        await acting.Api.StorageServers.ScanAsync(serverId, cancellationToken);
        output.Line($"a scan of file server {serverId} was requested, its result: server scan show {serverId}");
    }

    private async Task ShowScanAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        printer.PrintScan(await acting.Api.StorageServers.GetScanAsync(serverId, cancellationToken));
    }

    private async Task RemoveAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var yes = arguments.Flag("yes");
        var serverId = arguments.RequiredGuid("serverId");
        arguments.End();
        if (!await prompt.ConfirmAsync($"remove file server {serverId}", yes, cancellationToken))
            return;

        await acting.Api.StorageServers.RemoveAsync(serverId, cancellationToken);
        output.Line($"file server {serverId} removed");
    }
}

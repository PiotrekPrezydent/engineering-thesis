using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Plugins;

// the plugins this console hosts, as it runs them; they are always of this client, so as does not apply here
public sealed class LocalPluginCommands(DaraClient client, PluginPrinter printer) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("mp", "mp", "the plugins of this client: state, where they run, functions and their set values", ShowAsync),
        new("mp sync", "mp sync", "reads the manifest again, loads what changed, then shows the plugins", SyncAsync)
    ];

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        await PrintAsync(cancellationToken);
    }

    private async Task SyncAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        arguments.End();
        client.SyncPlugins();
        await client.WhenPluginsSyncedAsync(cancellationToken);
        await PrintAsync(cancellationToken);
    }

    private async Task PrintAsync(CancellationToken cancellationToken)
    {
        var manifest = await client.Api.Installations.GetManifestAsync(cancellationToken);
        printer.PrintLocal(client.Plugins, manifest.Items);
    }
}

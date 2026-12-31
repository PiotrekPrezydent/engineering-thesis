using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Cli.Commands.Plugins;

// the plugins this console hosts, as it runs them; they are always of this client. Their state is known here, only the set
// values come from the server, so a server that does not answer hides nothing but them
public sealed class LocalPluginCommands(DaraClient client, PluginPrinter printer, ConsoleOutput output) : ICommandSet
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
        IReadOnlyList<ManifestEntryResponse> manifest = [];
        try
        {
            manifest = (await client.Api.Installations.GetManifestAsync(cancellationToken)).Items;
        }
        catch (Exception e) when (e is DaraApiException or HttpRequestException
                                      || e is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            output.Error($"the set values of the functions could not be read: {e.Message}");
        }

        printer.PrintLocal(client.Plugins, manifest);
    }
}

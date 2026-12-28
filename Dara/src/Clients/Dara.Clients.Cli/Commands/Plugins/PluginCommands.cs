using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Sdk;

namespace Dara.Clients.Cli.Commands.Plugins;

// the plugins this client sees and a new plugin from a file on this computer; the documentation is a json file with the methods of the
// release ({"methods":[{"methodKey":..., "description":..., "parameters":[...]}]})
public sealed class PluginCommands(DaraClient client, PluginPrinter printer, ConsoleOutput output) : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("plugins", "plugins [--server serverId] [--installable]",
            "the plugins this client sees; --installable lists those it may install, each with whether it is installed", ListAsync),
        new("plugin add", "plugin add <file.dll> [--docs file.json] [--name n] [--description d]",
            "uploads a new plugin to the default file server; its later releases are uploaded in the panel", AddAsync),
        new("plugin show", "plugin show <pluginId>", "one plugin with its releases and the methods of the current release", ShowAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.GuidOption("server");
        var installable = arguments.Flag("installable");
        arguments.End();
        printer.PrintPlugins((await client.Api.Plugins.ListAsync(serverId, installable, cancellationToken)).Items);
    }

    private async Task AddAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var docs = arguments.Option("docs");
        var name = arguments.Option("name");
        var description = arguments.Option("description");
        var path = arguments.RequiredText("file.dll");
        arguments.End();
        await using var file = OpenFile(path);
        await using var documentation = docs is null ? null : OpenFile(docs);
        var created = await client.Api.Plugins.AddAsync(name, file, Path.GetFileName(path), documentation, description,
            cancellationToken);
        output.Line($"plugin added: {created.Id}; plugin show {created.Id}");
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var pluginId = arguments.RequiredGuid("pluginId");
        arguments.End();
        printer.PrintPlugin(await client.Api.Plugins.GetAsync(pluginId, cancellationToken));
    }

    private static FileStream OpenFile(string path)
    {
        return File.Exists(path) ? File.OpenRead(path) : throw new CommandUsageException($"no file {Path.GetFullPath(path)}");
    }
}

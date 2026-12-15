using System.Text.Json;
using Dara.Clients.Cli.Commands.Core;
using Dara.Clients.Cli.Input;
using Dara.Clients.Cli.Output;
using Dara.Clients.Cli.Shell;
using Dara.Contracts.Plugins.Requests;

namespace Dara.Clients.Cli.Commands.Plugins;

// plugins and their releases from files on this computer; the documentation is a json file with the methods of the
// release ({"methods":[{"methodKey":..., "description":..., "parameters":[...]}]})
public sealed class PluginCommands(ActingContext acting, ConsolePrompt prompt, PluginPrinter printer, ConsoleOutput output)
    : ICommandSet
{
    public IEnumerable<ConsoleCommand> Commands =>
    [
        new("plugins", "plugins [--server serverId] [--installable]",
            "the plugins this client sees; --installable lists those it may install, each with whether it is installed", ListAsync),
        new("plugin add", "plugin add <file.dll> [--docs file.json] [--server serverId] [--name n] [--description d]",
            "uploads a new plugin; without --server it goes to the default file server", AddAsync),
        new("plugin release", "plugin release <pluginId> <file.dll> [--docs file.json]",
            "uploads a new release of a plugin, it becomes the current one", ReleaseAsync),
        new("plugin show", "plugin show <pluginId>", "one plugin with its releases and the methods of the current release", ShowAsync),
        new("plugin change", "plugin change <pluginId> [--name n] [--description d]", "renames a plugin or changes its description",
            ChangeAsync),
        new("plugin remove", "plugin remove <pluginId> [--yes]", "removes a plugin", RemoveAsync),
        new("plugin docs", "plugin docs <pluginId> <file.json>", "replaces the whole documentation of the current release",
            DocsAsync)
    ];

    private async Task ListAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var serverId = arguments.GuidOption("server");
        var installable = arguments.Flag("installable");
        arguments.End();
        printer.PrintPlugins((await acting.Api.Plugins.ListAsync(serverId, installable, cancellationToken)).Items);
    }

    private async Task AddAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var docs = arguments.Option("docs");
        var serverId = arguments.GuidOption("server");
        var name = arguments.Option("name");
        var description = arguments.Option("description");
        var path = arguments.RequiredText("file.dll");
        arguments.End();
        await using var file = OpenFile(path);
        await using var documentation = docs is null ? null : OpenFile(docs);
        var created = await acting.Api.Plugins.AddAsync(serverId, name, file, Path.GetFileName(path), documentation, description,
            cancellationToken);
        output.Line($"plugin added: {created.Id}; plugin show {created.Id}");
    }

    private async Task ReleaseAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var docs = arguments.Option("docs");
        var pluginId = arguments.RequiredGuid("pluginId");
        var path = arguments.RequiredText("file.dll");
        arguments.End();
        await using var file = OpenFile(path);
        await using var documentation = docs is null ? null : OpenFile(docs);
        var created = await acting.Api.Plugins.UploadReleaseAsync(pluginId, file, Path.GetFileName(path), documentation,
            cancellationToken);
        output.Line($"release {created.Id} of plugin {pluginId} uploaded; installations update after install target");
    }

    private async Task ShowAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var pluginId = arguments.RequiredGuid("pluginId");
        arguments.End();
        printer.PrintPlugin(await acting.Api.Plugins.GetAsync(pluginId, cancellationToken));
    }

    private async Task ChangeAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var name = arguments.Option("name");
        var description = arguments.Option("description");
        var pluginId = arguments.RequiredGuid("pluginId");
        arguments.End();
        if (name is null && description is null)
            throw new CommandUsageException("nothing to change: give --name or --description");

        await acting.Api.Plugins.ChangeAsync(pluginId, new ChangePluginRequest(name, description), cancellationToken);
        output.Line($"plugin {pluginId} changed");
    }

    private async Task RemoveAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var yes = arguments.Flag("yes");
        var pluginId = arguments.RequiredGuid("pluginId");
        arguments.End();
        if (!await prompt.ConfirmAsync($"remove plugin {pluginId}", yes, cancellationToken))
            return;

        await acting.Api.Plugins.RemoveAsync(pluginId, cancellationToken);
        output.Line($"plugin {pluginId} removed");
    }

    private async Task DocsAsync(CommandArguments arguments, CancellationToken cancellationToken)
    {
        var pluginId = arguments.RequiredGuid("pluginId");
        var path = arguments.RequiredText("file.json");
        arguments.End();
        ChangeDocumentationRequest? documentation;
        await using (var file = OpenFile(path))
        {
            try
            {
                documentation = await JsonSerializer.DeserializeAsync<ChangeDocumentationRequest>(file, JsonSerializerOptions.Web,
                    cancellationToken);
            }
            catch (JsonException e)
            {
                throw new CommandUsageException($"{path} is not the json of a documentation: {e.Message}");
            }
        }

        if (documentation?.Methods is null)
            throw new CommandUsageException($"{path} has no \"methods\"");

        await acting.Api.Plugins.ChangeDocumentationAsync(pluginId, documentation.Methods, cancellationToken);
        output.Line($"documentation of plugin {pluginId} replaced: {documentation.Methods.Count} methods");
    }

    private static FileStream OpenFile(string path)
    {
        return File.Exists(path) ? File.OpenRead(path) : throw new CommandUsageException($"no file {Path.GetFullPath(path)}");
    }
}

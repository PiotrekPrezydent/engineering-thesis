using System.Text.Json;
using Dara.Server.Apps.API.Common.Seeding;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Server.Modules.Plugins.Application.Collections.SubscribeCollection;
using Dara.Server.Modules.Plugins.Application.Installations.InstallPlugin;
using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationVariable;
using Dara.Server.Modules.Plugins.Application.Plugins.AddPlugin;
using Dara.Server.Modules.Plugins.Application.Plugins.BindParameter;
using Dara.Server.Modules.Plugins.Application.Plugins.DefineVariable;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Rules;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Apps.API.Modules.Plugins;

// the sample plugins of Clients/Plugins in a default collection, installed on the seeded clients. The seed only assigns
// them: each device downloads and confirms its plugins itself, and EnableSeededInstallationsHandler switches every
// seeded installation on with all its functions once, after its first confirmation, as the owner would in the panel
public class PluginsSeeder : ISeeder
{
    private const string CollectionName = "Sample plugins";

    // the folder of Files, bound as fixed: each client gets its own folder named after it (see Clients.Plugins.Files)
    private const string FilesPlugin = "Files";
    private const string FolderVariable = "Folder";
    private const string FolderParameter = "folder";
    private static readonly string[] FilesFunctions = ["Files.CreateTextFile", "Files.ReadTextFile", "Files.ListFiles", "Files.DeleteFile"];

    // the sample plugins are built and copied next to the host by its project references
    private static readonly string[] Samples = [FilesPlugin, "Lights", "Music", "RoomComputer"];

    // Bob-Phone and Bob-Laptop are the two clients of the manual run, so both have Files
    private static readonly IReadOnlyDictionary<string, string[]> PluginsByClient = new Dictionary<string, string[]>
    {
        ["Bob-Phone"] = ["Music", "Lights", FilesPlugin],
        ["Bob-Laptop"] = [FilesPlugin, "Music"],
        ["Bob-Smartwatch"] = ["Lights"],
        ["Room-101-Computer-01"] = ["RoomComputer", "Lights"],
        ["Room-101-Computer-02"] = ["RoomComputer", "Lights"]
    };

    private readonly IPluginsModule _pluginsModule;
    private readonly SeedEnvironment _environment;
    private readonly SeededInstallations _seeded;
    private readonly ILogger<PluginsSeeder> _logger;

    public PluginsSeeder(IPluginsModule pluginsModule, SeedEnvironment environment, SeededInstallations seeded, ILogger<PluginsSeeder> logger)
    {
        _pluginsModule = pluginsModule;
        _environment = environment;
        _seeded = seeded;
        _logger = logger;
    }

    public async Task SeedAsync(SeedData data, CancellationToken cancellationToken)
    {
        var collectionId = await _pluginsModule.ExecuteCommandAsync<CreateCollectionCommand, Guid>(
            new CreateCollectionCommand(data.UserIds[data.ServerAdmin], CollectionName, "Plugins that come with the server", IsDefault: true));

        // the identity seeder ran before, so the subscription of a new user may not be done yet: subscribe the account
        // as soon as its subscriber exists
        foreach (var account in data.Accounts)
        {
            var userId = data.UserIds[account.Login];
            await _environment.WaitUntilAsync(() => SubscribeAsync(userId, collectionId), $"the subscriber of {account.Login}", cancellationToken);
        }

        var pluginIds = new Dictionary<string, Guid>();
        foreach (var name in Samples)
        {
            var assembly = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, $"Clients.Plugins.{name}.dll"), cancellationToken);
            pluginIds[name] = await _pluginsModule.ExecuteCommandAsync<AddPluginCommand, Guid>(new AddPluginCommand(collectionId, name, assembly));
        }

        var folderId = await DefineFolderAsync(pluginIds[FilesPlugin]);

        var installations = 0;
        foreach (var (clientName, plugins) in PluginsByClient)
        {
            var clientId = data.ClientIds[clientName];
            foreach (var plugin in plugins)
            {
                var installationId = await InstallAsync(clientId, pluginIds[plugin], cancellationToken);
                if (plugin == FilesPlugin)
                {
                    await _pluginsModule.ExecuteCommandAsync(
                        new SetInstallationVariableCommand(installationId, folderId, JsonSerializer.Serialize(clientName)));
                }

                _seeded.Add(clientId, installationId);
                installations++;
            }
        }

        _logger.LogInformation("Seeded {Plugins} plugins in {Installations} installations on {Clients} clients; each is enabled after its device confirms it",
            pluginIds.Count, installations, PluginsByClient.Count);
    }

    // the default is dara-files itself, the seeded clients get their own folders
    private async Task<Guid> DefineFolderAsync(Guid filesId)
    {
        var folderId = await _pluginsModule.ExecuteCommandAsync<DefineVariableCommand, Guid>(
            new DefineVariableCommand(filesId, FolderVariable, new StringType(), JsonSerializer.Serialize("")));

        foreach (var function in FilesFunctions)
            await _pluginsModule.ExecuteCommandAsync(new BindParameterCommand(filesId, function, FolderParameter, folderId, BindingMode.Fixed));

        return folderId;
    }

    // false while the subscriber of the user does not exist yet
    private async Task<bool> SubscribeAsync(Guid userId, Guid collectionId)
    {
        try
        {
            await _pluginsModule.ExecuteCommandAsync(new SubscribeCollectionCommand(userId, collectionId));
            return true;
        }
        catch (BuisnessRuleValidationException exception) when (exception.BrokenRule is CollectionCannotBeSubscribedTwiceRule)
        {
            return true;
        }
        catch (EntityNotFoundException)
        {
            return false;
        }
    }

    // the registry of the client comes from its registration event, so the install is tried until the registry exists
    private async Task<Guid> InstallAsync(Guid clientId, Guid pluginId, CancellationToken cancellationToken)
    {
        var installationId = Guid.Empty;
        await _environment.WaitUntilAsync(async () =>
        {
            try
            {
                installationId = await _pluginsModule.ExecuteCommandAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(clientId, pluginId));
                return true;
            }
            catch (EntityNotFoundException)
            {
                return false;
            }
        }, $"the plugin registry of client {clientId}", cancellationToken);

        return installationId;
    }
}

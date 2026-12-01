using Dara.Server.Apps.API.Common.Seeding;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Application;
using Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantFunctions;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Server.Modules.Plugins.Application.Collections.SubscribeCollection;
using Dara.Server.Modules.Plugins.Application.Installations.ConfirmInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Server.Modules.Plugins.Application.Installations.InstallPlugin;
using Dara.Server.Modules.Plugins.Application.Plugins.AddPlugin;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Rules;

namespace Dara.Server.Apps.API.Modules.Plugins;

// the sample plugins of Clients/Plugins in a default collection, installed on the seeded clients. Until a client has its
// own plugin runtime (TASK-ENG-047) the seeder acts for the client: it confirms every installation and switches it on
public class PluginsSeeder : ISeeder
{
    private const string CollectionName = "Sample plugins";

    // the sample plugins are built and copied next to the host by its project references
    private static readonly string[] Samples = ["Files", "Lights", "Music", "RoomComputer"];

    private static readonly IReadOnlyDictionary<string, string[]> PluginsByClient = new Dictionary<string, string[]>
    {
        ["Bob-Phone"] = ["Music", "Lights"],
        ["Bob-Laptop"] = ["Files", "Music"],
        ["Bob-Smartwatch"] = ["Lights"],
        ["Room-101-Computer-01"] = ["RoomComputer", "Lights"],
        ["Room-101-Computer-02"] = ["RoomComputer", "Lights"]
    };

    private readonly IPluginsModule _pluginsModule;
    private readonly IOrchestrationModule _orchestrationModule;
    private readonly SeedEnvironment _environment;
    private readonly ILogger<PluginsSeeder> _logger;

    public PluginsSeeder(IPluginsModule pluginsModule, IOrchestrationModule orchestrationModule, SeedEnvironment environment, ILogger<PluginsSeeder> logger)
    {
        _pluginsModule = pluginsModule;
        _orchestrationModule = orchestrationModule;
        _environment = environment;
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

        var expected = new Dictionary<Guid, int>();
        foreach (var (clientName, plugins) in PluginsByClient)
        {
            var clientId = data.ClientIds[clientName];
            foreach (var plugin in plugins)
                await InstallAsync(clientId, pluginIds[plugin], cancellationToken);

            expected[clientId] = await ConfirmAndEnableAsync(clientId);
        }

        // participants get the functions from the plugins event asynchronously
        await _environment.WaitUntilAsync(async () =>
        {
            foreach (var (clientId, count) in expected)
            {
                var functions = await _orchestrationModule.ExecuteQueryAsync<GetParticipantFunctionsQuery, List<ParticipantFunctionDto>>(new GetParticipantFunctionsQuery(clientId));
                if (functions.Count != count)
                    return false;
            }

            return true;
        }, "plugin functions of seeded participants", cancellationToken);

        _logger.LogInformation("Seeded {Plugins} plugins installed on {Clients} clients", pluginIds.Count, expected.Count);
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
    private async Task InstallAsync(Guid clientId, Guid pluginId, CancellationToken cancellationToken)
    {
        await _environment.WaitUntilAsync(async () =>
        {
            try
            {
                await _pluginsModule.ExecuteCommandAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(clientId, pluginId));
                return true;
            }
            catch (EntityNotFoundException)
            {
                return false;
            }
        }, $"the plugin registry of client {clientId}", cancellationToken);
    }

    // returns how many functions the client has enabled
    private async Task<int> ConfirmAndEnableAsync(Guid clientId)
    {
        var wanted = await _pluginsModule.ExecuteQueryAsync<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>(new GetClientPluginsQuery(clientId));
        foreach (var plugin in wanted)
        {
            await _pluginsModule.ExecuteCommandAsync(new ConfirmInstallationCommand(clientId, plugin.PluginInstallationId, plugin.ReleaseId, plugin.ReleaseHash));
            await _pluginsModule.ExecuteCommandAsync(new EnableInstallationCommand(plugin.PluginInstallationId));
        }

        var installations = await _pluginsModule.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(clientId));
        foreach (var installation in installations)
        {
            foreach (var function in installation.Functions)
                await _pluginsModule.ExecuteCommandAsync(new EnableInstallationFunctionCommand(installation.Id, function.Name));
        }

        return installations.Sum(i => i.Functions.Count);
    }
}

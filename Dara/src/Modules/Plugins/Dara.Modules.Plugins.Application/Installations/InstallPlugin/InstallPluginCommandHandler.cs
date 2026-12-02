using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Installations.InstallPlugin;

public class InstallPluginCommandHandler : ICommandHandler<InstallPluginCommand, Guid>
{
    private readonly IClientPluginRegistryRepository _registries;
    private readonly IPluginRepository _plugins;
    private readonly ICollectionSubscriberRepository _subscribers;
    private readonly IPluginInstallationRepository _installations;

    public InstallPluginCommandHandler(
        IClientPluginRegistryRepository registries,
        IPluginRepository plugins,
        ICollectionSubscriberRepository subscribers,
        IPluginInstallationRepository installations)
    {
        _registries = registries;
        _plugins = plugins;
        _subscribers = subscribers;
        _installations = installations;
    }

    public async Task<Guid> HandleAsync(InstallPluginCommand command)
    {
        var registry = await _registries.GetByIdAsync(new ClientId(command.ClientId));
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var owner = await _subscribers.GetByIdAsync(registry.OwnerId);

        // the registry guards the rules, the handler stores the installation it returns
        var installation = registry.AddPlugin(plugin, owner);
        await _installations.AddAsync(installation);

        return installation.Id.Value;
    }
}

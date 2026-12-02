using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Cascades.RemovePluginFromClient;

public class RemovePluginFromClientCommandHandler : ICommandHandler<RemovePluginFromClientCommand>
{
    private readonly IClientPluginRegistryRepository _registries;
    private readonly IPluginInstallationRepository _installations;

    public RemovePluginFromClientCommandHandler(IClientPluginRegistryRepository registries, IPluginInstallationRepository installations)
    {
        _registries = registries;
        _installations = installations;
    }

    public async Task HandleAsync(RemovePluginFromClientCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        var pluginId = new PluginId(command.PluginId);

        // the user may have uninstalled it in the meantime
        var registry = await _registries.FindByIdAsync(clientId);
        if (registry is null || registry.Plugins.All(p => p.PluginId != pluginId))
        {
            return;
        }

        var removed = registry.RemovePlugin(pluginId, await _installations.GetByClientAsync(clientId));
        foreach (var installation in removed)
        {
            _installations.Remove(installation);
        }
    }
}

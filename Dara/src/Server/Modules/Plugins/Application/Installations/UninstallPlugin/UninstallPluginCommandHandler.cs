using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.UninstallPlugin;

public class UninstallPluginCommandHandler : ICommandHandler<UninstallPluginCommand>
{
    private readonly IClientPluginRegistryRepository _registries;
    private readonly IPluginInstallationRepository _installations;

    public UninstallPluginCommandHandler(IClientPluginRegistryRepository registries, IPluginInstallationRepository installations)
    {
        _registries = registries;
        _installations = installations;
    }

    public async Task HandleAsync(UninstallPluginCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        var registry = await _registries.GetByIdAsync(clientId);

        var removed = registry.RemovePlugin(new PluginId(command.PluginId), await _installations.GetByClientAsync(clientId));
        foreach (var installation in removed)
        {
            _installations.Remove(installation);
        }
    }
}

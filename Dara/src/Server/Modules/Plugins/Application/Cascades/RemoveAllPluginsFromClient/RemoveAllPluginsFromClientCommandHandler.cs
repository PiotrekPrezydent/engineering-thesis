using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveAllPluginsFromClient;

public class RemoveAllPluginsFromClientCommandHandler : ICommandHandler<RemoveAllPluginsFromClientCommand>
{
    private readonly IClientPluginRegistryRepository _registries;
    private readonly IPluginInstallationRepository _installations;

    public RemoveAllPluginsFromClientCommandHandler(IClientPluginRegistryRepository registries, IPluginInstallationRepository installations)
    {
        _registries = registries;
        _installations = installations;
    }

    public async Task HandleAsync(RemoveAllPluginsFromClientCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        var registry = await _registries.FindByIdAsync(clientId);
        if (registry is null)
        {
            return;
        }

        var removed = registry.RemoveAll(await _installations.GetByClientAsync(clientId));
        foreach (var installation in removed)
        {
            _installations.Remove(installation);
        }
    }
}

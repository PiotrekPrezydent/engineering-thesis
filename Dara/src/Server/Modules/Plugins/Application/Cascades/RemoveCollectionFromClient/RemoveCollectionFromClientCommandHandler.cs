using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveCollectionFromClient;

public class RemoveCollectionFromClientCommandHandler : ICommandHandler<RemoveCollectionFromClientCommand>
{
    private readonly IClientPluginRegistryRepository _registries;
    private readonly IPluginInstallationRepository _installations;

    public RemoveCollectionFromClientCommandHandler(IClientPluginRegistryRepository registries, IPluginInstallationRepository installations)
    {
        _registries = registries;
        _installations = installations;
    }

    public async Task HandleAsync(RemoveCollectionFromClientCommand command)
    {
        var clientId = new ClientId(command.ClientId);
        var registry = await _registries.FindByIdAsync(clientId);
        if (registry is null)
        {
            return;
        }

        var removed = registry.RemoveCollection(new PluginCollectionId(command.CollectionId), await _installations.GetByClientAsync(clientId));
        foreach (var installation in removed)
        {
            _installations.Remove(installation);
        }
    }
}

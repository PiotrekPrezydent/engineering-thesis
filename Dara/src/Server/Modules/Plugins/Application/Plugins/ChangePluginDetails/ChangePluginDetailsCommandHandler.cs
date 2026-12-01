using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.ChangePluginDetails;

public class ChangePluginDetailsCommandHandler : ICommandHandler<ChangePluginDetailsCommand>
{
    private readonly IPluginRepository _plugins;

    public ChangePluginDetailsCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(ChangePluginDetailsCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var collectionPlugins = await _plugins.GetByCollectionAsync(plugin.CollectionId);
        plugin.ChangeDetails(collectionPlugins, command.Name, command.Description);
    }
}

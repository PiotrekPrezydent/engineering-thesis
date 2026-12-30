using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.ChangePlugin;

internal class ChangePluginCommandHandler : ICommandHandler<ChangePluginCommand>
{
    private readonly IPluginRepository _plugins;

    public ChangePluginCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(ChangePluginCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        var ownerPlugins = await _plugins.GetByOwnerOnServerAsync(plugin.ServerId, plugin.OwnerId);

        plugin.ChangeDetails(ownerPlugins, command.Name ?? plugin.Name, command.Description ?? plugin.Description);
    }
}

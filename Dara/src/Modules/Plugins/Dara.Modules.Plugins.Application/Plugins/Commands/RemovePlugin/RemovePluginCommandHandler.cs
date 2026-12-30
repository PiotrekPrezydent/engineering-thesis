using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;

internal class RemovePluginCommandHandler : ICommandHandler<RemovePluginCommand>
{
    private readonly IPluginRepository _plugins;

    public RemovePluginCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(RemovePluginCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.Remove();
    }
}

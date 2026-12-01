using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.RemovePlugin;

public class RemovePluginCommandHandler : ICommandHandler<RemovePluginCommand>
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

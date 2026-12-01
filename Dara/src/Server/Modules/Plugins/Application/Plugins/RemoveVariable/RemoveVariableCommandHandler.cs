using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.RemoveVariable;

public class RemoveVariableCommandHandler : ICommandHandler<RemoveVariableCommand>
{
    private readonly IPluginRepository _plugins;

    public RemoveVariableCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(RemoveVariableCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.RemoveVariable(new PluginVariableId(command.VariableId));
    }
}

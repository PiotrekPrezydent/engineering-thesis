using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.RemoveVariable;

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

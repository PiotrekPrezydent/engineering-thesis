using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DefineVariable;

public class DefineVariableCommandHandler : ICommandHandler<DefineVariableCommand, Guid>
{
    private readonly IPluginRepository _plugins;

    public DefineVariableCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task<Guid> HandleAsync(DefineVariableCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));

        return plugin.DefineVariable(command.Key, command.Type, command.DefaultJson).Value;
    }
}

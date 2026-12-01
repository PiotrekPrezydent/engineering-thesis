using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.BindParameter;

public class BindParameterCommandHandler : ICommandHandler<BindParameterCommand>
{
    private readonly IPluginRepository _plugins;

    public BindParameterCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(BindParameterCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.BindParameter(command.FunctionName, command.ParameterName, new PluginVariableId(command.VariableId), command.Mode);
    }
}

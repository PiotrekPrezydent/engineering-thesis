using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.UnbindParameter;

public class UnbindParameterCommandHandler : ICommandHandler<UnbindParameterCommand>
{
    private readonly IPluginRepository _plugins;

    public UnbindParameterCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(UnbindParameterCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.UnbindParameter(command.FunctionName, command.ParameterName);
    }
}

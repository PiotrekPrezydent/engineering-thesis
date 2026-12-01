using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DescribeParameter;

public class DescribeParameterCommandHandler : ICommandHandler<DescribeParameterCommand>
{
    private readonly IPluginRepository _plugins;

    public DescribeParameterCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(DescribeParameterCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.DescribeParameter(command.FunctionName, command.ParameterName, command.Description);
    }
}

using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DescribeFunction;

public class DescribeFunctionCommandHandler : ICommandHandler<DescribeFunctionCommand>
{
    private readonly IPluginRepository _plugins;

    public DescribeFunctionCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(DescribeFunctionCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.DescribeFunction(command.FunctionName, command.Description);
    }
}

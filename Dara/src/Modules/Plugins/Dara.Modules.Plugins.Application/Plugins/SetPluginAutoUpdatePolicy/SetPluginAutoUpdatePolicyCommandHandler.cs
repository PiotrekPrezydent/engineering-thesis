using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;

public class SetPluginAutoUpdatePolicyCommandHandler : ICommandHandler<SetPluginAutoUpdatePolicyCommand>
{
    private readonly IPluginRepository _plugins;

    public SetPluginAutoUpdatePolicyCommandHandler(IPluginRepository plugins)
    {
        _plugins = plugins;
    }

    public async Task HandleAsync(SetPluginAutoUpdatePolicyCommand command)
    {
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        plugin.SetAutoUpdatePolicy(command.AllowsAutoUpdate);
    }
}

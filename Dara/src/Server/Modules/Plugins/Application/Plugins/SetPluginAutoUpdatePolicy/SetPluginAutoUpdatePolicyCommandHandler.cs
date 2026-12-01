using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.SetPluginAutoUpdatePolicy;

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

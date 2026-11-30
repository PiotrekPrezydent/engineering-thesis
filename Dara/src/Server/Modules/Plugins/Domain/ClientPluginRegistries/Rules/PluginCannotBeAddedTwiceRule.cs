using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Rules;

// at most one installation of a plugin on a client
public class PluginCannotBeAddedTwiceRule : IBuisnessRule
{
    private readonly IReadOnlyList<RegisteredPlugin> _plugins;
    private readonly PluginId _pluginId;

    public PluginCannotBeAddedTwiceRule(IReadOnlyList<RegisteredPlugin> plugins, PluginId pluginId)
    {
        _plugins = plugins;
        _pluginId = pluginId;
    }

    public string Message => "Client already has this plugin";

    public bool IsBroken()
    {
        return _plugins.Any(p => p.PluginId == _pluginId);
    }
}

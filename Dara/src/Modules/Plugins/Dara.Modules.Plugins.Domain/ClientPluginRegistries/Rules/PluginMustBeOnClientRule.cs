using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.ClientPluginRegistries.Rules;

public class PluginMustBeOnClientRule : IBuisnessRule
{
    private readonly IReadOnlyList<RegisteredPlugin> _plugins;
    private readonly PluginId _pluginId;

    public PluginMustBeOnClientRule(IReadOnlyList<RegisteredPlugin> plugins, PluginId pluginId)
    {
        _plugins = plugins;
        _pluginId = pluginId;
    }

    public string Message => "Client has no such plugin";

    public bool IsBroken()
    {
        return _plugins.All(p => p.PluginId != _pluginId);
    }
}

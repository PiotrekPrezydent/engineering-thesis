using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

public class ReleaseMustBelongToPluginRule : IBuisnessRule
{
    private readonly Plugin _plugin;
    private readonly PluginReleaseId _releaseId;

    public ReleaseMustBelongToPluginRule(Plugin plugin, PluginReleaseId releaseId)
    {
        _plugin = plugin;
        _releaseId = releaseId;
    }

    public string Message => "Plugin has no such release";

    public bool IsBroken()
    {
        return _plugin.FindRelease(_releaseId) is null;
    }
}

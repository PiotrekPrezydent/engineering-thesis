using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

public class PluginMustAllowAutoUpdateRule : IBuisnessRule
{
    private readonly bool _allowsAutoUpdate;

    public PluginMustAllowAutoUpdateRule(bool allowsAutoUpdate)
    {
        _allowsAutoUpdate = allowsAutoUpdate;
    }

    public string Message => "Plugin does not allow auto update";

    public bool IsBroken()
    {
        return !_allowsAutoUpdate;
    }
}

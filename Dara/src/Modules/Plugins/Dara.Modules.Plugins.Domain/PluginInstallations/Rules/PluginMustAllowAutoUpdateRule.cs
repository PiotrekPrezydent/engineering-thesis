namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

public class PluginMustAllowAutoUpdateRule : IBusinessRule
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

using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// what the user changed about one method of the plugin on this client
public abstract record InstallationSetting(string MethodKey) : IValueObject
{
    // the same rules as for a new setting; a setting that does not fit stays stored and is not used
    public virtual bool Fits(PluginRelease release, PluginDocumentation documentation)
    {
        return !new SettingMustMatchReleaseRule(release, this).IsBroken();
    }
}

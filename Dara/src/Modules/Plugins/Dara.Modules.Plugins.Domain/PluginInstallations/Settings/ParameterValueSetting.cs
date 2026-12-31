using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// a json value for one parameter, a parameter has at most one
public abstract record ParameterValueSetting(string MethodKey, string ParameterName, string ValueJson) : InstallationSetting(MethodKey)
{
    public override bool Fits(PluginRelease release, PluginDocumentation documentation)
    {
        return base.Fits(release, documentation)
            && !new ParameterMustBeConfigurableRule(documentation, this).IsBroken()
            && !new ValueMustMatchTypeRule(release.FindMethod(MethodKey)!.FindParameter(ParameterName)!.Type, ValueJson).IsBroken();
    }
}

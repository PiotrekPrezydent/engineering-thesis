using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

// a new setting is about a method and a parameter the target release has
public class SettingMustMatchReleaseRule : IBusinessRule
{
    private readonly PluginRelease _release;
    private readonly InstallationSetting _setting;

    public SettingMustMatchReleaseRule(PluginRelease release, InstallationSetting setting)
    {
        _release = release;
        _setting = setting;
    }

    public string Message => _setting is ParameterValueSetting value
        ? $"Release has no parameter {value.ParameterName} of method {value.MethodKey}"
        : $"Release has no method {_setting.MethodKey}";

    public bool IsBroken()
    {
        var method = _release.FindMethod(_setting.MethodKey);
        return method is null || (_setting is ParameterValueSetting value && method.FindParameter(value.ParameterName) is null);
    }
}

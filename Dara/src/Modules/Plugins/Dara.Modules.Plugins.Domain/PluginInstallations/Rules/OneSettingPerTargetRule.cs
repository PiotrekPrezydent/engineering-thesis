using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

// a method is disabled once and a parameter has one value, default or fixed
public class OneSettingPerTargetRule : IBusinessRule
{
    private readonly IReadOnlyList<InstallationSetting> _settings;

    public OneSettingPerTargetRule(IReadOnlyList<InstallationSetting> settings)
    {
        _settings = settings;
    }

    public string Message => "A method or a parameter has more than one setting";

    public bool IsBroken()
    {
        return _settings
            .GroupBy(s => (s.MethodKey, (s as ParameterValueSetting)?.ParameterName))
            .Any(g => g.Count() > 1);
    }
}

using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

// the documentation says which values an installation sets; the model never gives a hidden parameter, so a default value
// of it would mean nothing
public class ParameterMustBeConfigurableRule : IBusinessRule
{
    private readonly ParameterDocumentation? _parameter;
    private readonly ParameterValueSetting _setting;

    public ParameterMustBeConfigurableRule(PluginDocumentation documentation, ParameterValueSetting setting)
    {
        _parameter = documentation.FindMethod(setting.MethodKey)?.FindParameter(setting.ParameterName);
        _setting = setting;
    }

    public string Message => _parameter is { IsConfigurable: true }
        ? $"Hidden parameter {_setting.ParameterName} of method {_setting.MethodKey} takes only a fixed value"
        : $"Parameter {_setting.ParameterName} of method {_setting.MethodKey} is not configurable";

    public bool IsBroken()
    {
        return _parameter is not { IsConfigurable: true } || (_parameter.IsHidden && _setting is not FixedParameterValue);
    }
}

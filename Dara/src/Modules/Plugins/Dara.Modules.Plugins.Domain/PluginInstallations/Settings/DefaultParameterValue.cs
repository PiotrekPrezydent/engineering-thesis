namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// the model sees the parameter as optional, the client puts the value when the model leaves it out
public sealed record DefaultParameterValue(string MethodKey, string ParameterName, string ValueJson)
    : ParameterValueSetting(MethodKey, ParameterName, ValueJson);

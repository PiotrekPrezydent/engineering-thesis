namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// the model does not see the parameter, the client always puts the value; limits of the device are set this way
public sealed record FixedParameterValue(string MethodKey, string ParameterName, string ValueJson)
    : ParameterValueSetting(MethodKey, ParameterName, ValueJson);

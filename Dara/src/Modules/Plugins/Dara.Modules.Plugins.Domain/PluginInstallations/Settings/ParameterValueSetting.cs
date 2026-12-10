namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// a json value for one parameter, a parameter has at most one
public abstract record ParameterValueSetting(string MethodKey, string ParameterName, string ValueJson) : InstallationSetting(MethodKey);

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// the model does not see the method and the client refuses to run it
public sealed record DisableMethod(string MethodKey) : InstallationSetting(MethodKey);

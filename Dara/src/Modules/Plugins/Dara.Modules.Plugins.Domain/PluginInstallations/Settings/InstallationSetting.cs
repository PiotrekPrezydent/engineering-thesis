namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// what the user changed about one method of the plugin on this client
public abstract record InstallationSetting(string MethodKey) : IValueObject;

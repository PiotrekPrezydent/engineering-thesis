namespace Dara.Modules.Plugins.Application.PluginInstallations;

// the kinds of settings in commands and in answers of the module; the stored json has names of its own
internal static class InstallationSettingKind
{
    public const string DisableMethod = "disable_method";
    public const string DefaultParameterValue = "default_parameter_value";
    public const string FixedParameterValue = "fixed_parameter_value";
}

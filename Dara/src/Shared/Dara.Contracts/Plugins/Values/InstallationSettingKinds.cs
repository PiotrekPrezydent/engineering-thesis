namespace Dara.Contracts.Plugins.Values;

public static class InstallationSettingKinds
{
    // the model does not see the method and the client refuses to run it
    public const string DisableMethod = "disable_method";
    // the model may leave the parameter out
    public const string DefaultParameterValue = "default_parameter_value";
    // the model does not see the parameter
    public const string FixedParameterValue = "fixed_parameter_value";
}

using System.Text.Json.Serialization;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

// what the user changed about one method of the plugin on this client
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(DisableMethod), "disable_method")]
[JsonDerivedType(typeof(DefaultParameterValue), "default_parameter_value")]
[JsonDerivedType(typeof(FixedParameterValue), "fixed_parameter_value")]
public abstract record InstallationSetting(string MethodKey) : IValueObject;

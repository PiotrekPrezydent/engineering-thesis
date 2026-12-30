namespace Dara.Contracts.Plugins.Requests;

// Kind is one of InstallationSettingKinds, disable_method has no parameter and no value
public record InstallationSettingRequest(string Kind, string MethodKey, string? ParameterName, string? ValueJson);

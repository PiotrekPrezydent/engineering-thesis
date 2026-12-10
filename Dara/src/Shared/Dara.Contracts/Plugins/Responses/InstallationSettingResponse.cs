namespace Dara.Contracts.Plugins.Responses;

// Kind is one of InstallationSettingKinds; an outdated setting does not fit the target release and is not used
public record InstallationSettingResponse(
    string Kind,
    string MethodKey,
    string? ParameterName,
    string? ValueJson,
    bool IsOutdated);

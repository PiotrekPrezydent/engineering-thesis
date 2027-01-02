namespace Dara.Contracts.Plugins.Responses;

// Kind is one of InstallationSettingKinds; an outdated setting does not fit the target release, during an update the installed
// one may still use it. An outdated fixed value keeps its method off until somebody removes it, the other ones do nothing
public record InstallationSettingResponse(
    string Kind,
    string MethodKey,
    string? ParameterName,
    string? ValueJson,
    bool IsOutdated,
    bool FitsInstalledRelease);

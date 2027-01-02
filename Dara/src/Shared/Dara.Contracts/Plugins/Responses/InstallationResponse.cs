namespace Dara.Contracts.Plugins.Responses;

// Status is one of InstallationStatuses; Update when the plugin has another release or documentation than the target, which
// waits for a consent; the methods are of the target release with the documentation the installation accepted, the installed
// ones of the release that still works during an update, null when it is the target or there is none
public record InstallationResponse(
    Guid Id,
    Guid PluginId,
    string PluginName,
    string Status,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    string? FailureReason,
    InstallationUpdateResponse? Update,
    bool IsPluginRemoved,
    IReadOnlyList<InstallationSettingResponse> Settings,
    IReadOnlyList<MethodResponse> Methods,
    IReadOnlyList<MethodResponse>? InstalledMethods);

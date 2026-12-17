namespace Dara.Contracts.Plugins.Responses;

// Status is one of InstallationStatuses; IsUpdateAvailable when the plugin has a newer release than the
// target, which waits for a consent; the methods are of the target release
public record InstallationResponse(
    Guid Id,
    Guid PluginId,
    string PluginName,
    string Status,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    string? FailureReason,
    bool IsUpdateAvailable,
    bool IsPluginRemoved,
    IReadOnlyList<InstallationSettingResponse> Settings,
    IReadOnlyList<MethodResponse> Methods);

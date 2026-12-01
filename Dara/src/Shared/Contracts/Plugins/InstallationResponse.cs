namespace Dara.Shared.Contracts.Plugins;

// the status is the name of the enum value: Pending, Installed, Updating, Failed
public record InstallationResponse(
    Guid Id,
    Guid PluginId,
    string PluginName,
    string Status,
    string TargetVersion,
    string? InstalledVersion,
    string CurrentVersion,
    bool IsUpdateAvailable,
    string? FailureReason,
    bool IsEnabled,
    bool AutoUpdate,
    bool PluginAllowsAutoUpdate,
    bool IsPluginRemoved,
    IReadOnlyList<InstalledFunctionResponse> Functions,
    IReadOnlyList<InstallationVariableResponse> Variables);

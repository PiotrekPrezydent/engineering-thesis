using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;

public record InstallationDto(
    Guid Id,
    Guid PluginId,
    string PluginName,
    InstallationStatus Status,
    string TargetVersion,
    string? InstalledVersion,
    string CurrentVersion,
    bool IsUpdateAvailable,
    string? FailureReason,
    bool IsEnabled,
    bool AutoUpdate,
    bool PluginAllowsAutoUpdate,
    bool IsPluginRemoved,
    IReadOnlyList<InstalledFunctionDto> Functions,
    IReadOnlyList<InstallationVariableDto> Variables);

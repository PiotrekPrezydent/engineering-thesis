using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Installations.Queries.Dtos;

// an update is available when the current release of the plugin is not the target; the methods are of the target release
public record InstallationDto(
    Guid Id,
    Guid PluginId,
    string PluginName,
    Guid SubscriberId,
    InstallationStatus Status,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    string? FailureReason,
    bool IsUpdateAvailable,
    bool IsPluginRemoved,
    IReadOnlyList<MethodDto> Methods,
    IReadOnlyList<InstallationSettingDto> Settings);

using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// the status is a name of InstallationStatus; the methods are of the target release as its accepted documentation describes
// them, the installed ones of the release that still works during an update, null when it is the target or there is none
public record InstallationDto(
    Guid Id,
    Guid PluginId,
    string PluginName,
    Guid SubscriberId,
    string Status,
    Guid TargetReleaseId,
    Guid? InstalledReleaseId,
    string? FailureReason,
    InstallationUpdateDto? Update,
    bool IsPluginRemoved,
    IReadOnlyList<MethodDto> Methods,
    IReadOnlyList<MethodDto>? InstalledMethods,
    IReadOnlyList<InstallationSettingDto> Settings)
{
    public bool IsUpdateAvailable => Update is not null;
}

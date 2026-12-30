using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// the status is a name of InstallationStatus; the methods are of the target release as its accepted documentation describes them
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
    IReadOnlyList<InstallationSettingDto> Settings)
{
    public bool IsUpdateAvailable => Update is not null;
}

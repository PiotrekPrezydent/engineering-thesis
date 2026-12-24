using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Installations.Queries.Dtos;

// the methods are of the target release as its accepted documentation describes them
public record InstallationDto(
    Guid Id,
    Guid PluginId,
    string PluginName,
    Guid SubscriberId,
    InstallationStatus Status,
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

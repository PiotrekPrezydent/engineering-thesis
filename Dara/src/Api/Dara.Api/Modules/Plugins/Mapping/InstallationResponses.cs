using Dara.Contracts.Plugins.Responses;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

namespace Dara.Api.Modules.Plugins.Mapping;

// an installation for the panel (methods of the target release, settings with the outdated ones marked) and the manifest
// entry for the device
public static class InstallationResponses
{
    public static InstallationResponse ToResponse(this InstallationDto installation)
    {
        return new InstallationResponse(installation.Id, installation.PluginId, installation.PluginName, installation.Status,
            installation.TargetReleaseId, installation.InstalledReleaseId, installation.FailureReason, installation.Update?.ToResponse(),
            installation.IsPluginRemoved, installation.Settings.Select(s => s.ToResponse()).ToList(),
            installation.Methods.Select(m => m.ToResponse()).ToList(), installation.InstalledMethods?.Select(m => m.ToResponse()).ToList());
    }

    public static InstallationUpdateResponse ToResponse(this InstallationUpdateDto update)
    {
        return new InstallationUpdateResponse(update.ReleaseId, update.DocumentationId, update.Methods.Select(m => m.ToResponse()).ToList());
    }

    public static InstallationSettingResponse ToResponse(this InstallationSettingDto setting)
    {
        return new InstallationSettingResponse(setting.Kind, setting.MethodKey, setting.ParameterName, setting.ValueJson,
            setting.IsOutdated, setting.FitsInstalledRelease);
    }

    public static ManifestEntryResponse ToResponse(this ManifestEntryDto entry)
    {
        return new ManifestEntryResponse(entry.PluginInstallationId, entry.PluginName, entry.ReleaseId, entry.ReleaseHash,
            entry.InstalledReleaseId, entry.InstalledReleaseHash, entry.HasFailed, entry.Methods.Select(m => m.ToResponse()).ToList());
    }

    public static ManifestMethodResponse ToResponse(this ManifestMethodDto method)
    {
        return new ManifestMethodResponse(method.MethodKey, method.TypeFullName, method.MethodName,
            method.DefaultValues.Select(v => v.ToResponse()).ToList(), method.FixedValues.Select(v => v.ToResponse()).ToList());
    }

    public static ManifestValueResponse ToResponse(this ManifestValueDto value)
    {
        return new ManifestValueResponse(value.ParameterName, value.ValueJson);
    }
}

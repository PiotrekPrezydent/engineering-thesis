using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

internal static class InstallationMapping
{
    // the plugin with its releases and documentations
    public static InstallationDto ToDto(this PluginInstallation installation, Plugin plugin)
    {
        var target = plugin.FindRelease(installation.TargetReleaseId)!;
        var documentation = plugin.FindDocumentation(installation.TargetDocumentationId)!;

        return new InstallationDto(
            installation.Id.Value,
            plugin.Id.Value,
            plugin.Name,
            installation.SubscriberId.Value,
            installation.Status.ToString(),
            target.Id.Value,
            installation.InstalledReleaseId?.Value,
            installation.FailureReason,
            GetUpdate(installation, plugin),
            plugin.IsRemoved,
            target.ToMethodDtos(documentation),
            GetInstalledMethods(installation, plugin),
            installation.Settings.Select(s => ToDto(s, !s.Fits(target, documentation), installation.FitsInstalledRelease(plugin, s))).ToList());
    }

    private static IReadOnlyList<MethodDto>? GetInstalledMethods(PluginInstallation installation, Plugin plugin)
    {
        if (installation is not { InstalledReleaseId: { } releaseId, InstalledDocumentationId: { } documentationId } || releaseId == installation.TargetReleaseId)
        {
            return null;
        }

        return plugin.FindRelease(releaseId)!.ToMethodDtos(plugin.FindDocumentation(documentationId)!);
    }

    private static InstallationUpdateDto? GetUpdate(PluginInstallation installation, Plugin plugin)
    {
        // a documentation belongs to one release, so a new release always brings another one
        if (plugin.IsRemoved || plugin.CurrentDocumentationId == installation.TargetDocumentationId)
        {
            return null;
        }

        return new InstallationUpdateDto(
            plugin.CurrentReleaseId.Value,
            plugin.CurrentDocumentationId.Value,
            plugin.CurrentRelease.ToMethodDtos(plugin.FindDocumentation(plugin.CurrentDocumentationId)!));
    }

    private static InstallationSettingDto ToDto(InstallationSetting setting, bool isOutdated, bool fitsInstalled)
    {
        return setting switch
        {
            DisableMethod s => new InstallationSettingDto(InstallationSettingKind.DisableMethod, s.MethodKey, null, null, isOutdated, fitsInstalled),
            DefaultParameterValue s => new InstallationSettingDto(InstallationSettingKind.DefaultParameterValue, s.MethodKey, s.ParameterName, s.ValueJson, isOutdated, fitsInstalled),
            FixedParameterValue s => new InstallationSettingDto(InstallationSettingKind.FixedParameterValue, s.MethodKey, s.ParameterName, s.ValueJson, isOutdated, fitsInstalled),
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "setting has no kind")
        };
    }
}

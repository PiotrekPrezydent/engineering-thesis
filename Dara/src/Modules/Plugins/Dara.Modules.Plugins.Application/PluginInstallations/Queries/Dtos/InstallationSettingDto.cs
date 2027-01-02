namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// the kind is the text the setting is stored with; an outdated setting does not fit the target release, during an update the
// installed one may still use it. An outdated fixed value keeps its method off, the other outdated ones do nothing
public record InstallationSettingDto(string Kind, string MethodKey, string? ParameterName, string? ValueJson, bool IsOutdated, bool FitsInstalledRelease);

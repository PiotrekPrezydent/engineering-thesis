namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;

// the kind is the text the setting is stored with; an outdated setting does not fit the target release and is not used
public record InstallationSettingDto(string Kind, string MethodKey, string? ParameterName, string? ValueJson, bool IsOutdated);

namespace Dara.Contracts.Plugins.Requests;

// the whole list, a setting that is not here is removed
public record ChangeInstallationSettingsRequest(IReadOnlyList<InstallationSettingRequest> Settings);

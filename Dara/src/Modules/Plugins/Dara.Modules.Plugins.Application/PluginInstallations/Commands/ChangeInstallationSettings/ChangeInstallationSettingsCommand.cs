using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;

// the whole list, a setting that is not here is removed
public record ChangeInstallationSettingsCommand(Guid InstallationId, Guid ClientId, IReadOnlyList<SettingToSave> Settings) : ICommand;

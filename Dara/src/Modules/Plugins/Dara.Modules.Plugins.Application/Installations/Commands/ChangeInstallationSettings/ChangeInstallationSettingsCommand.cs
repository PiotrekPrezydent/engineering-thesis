using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

namespace Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationSettings;

// the whole list, a setting that is not here is removed
public record ChangeInstallationSettingsCommand(Guid InstallationId, Guid ClientId, IReadOnlyList<InstallationSetting> Settings) : ICommand;

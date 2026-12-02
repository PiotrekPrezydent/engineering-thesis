using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;

public record SetInstallationAutoUpdateCommand(Guid InstallationId, bool AutoUpdate) : ICommand;

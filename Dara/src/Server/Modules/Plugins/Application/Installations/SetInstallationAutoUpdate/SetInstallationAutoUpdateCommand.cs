using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;

public record SetInstallationAutoUpdateCommand(Guid InstallationId, bool AutoUpdate) : ICommand;

using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.DisableInstallation;

public record DisableInstallationCommand(Guid InstallationId) : ICommand;

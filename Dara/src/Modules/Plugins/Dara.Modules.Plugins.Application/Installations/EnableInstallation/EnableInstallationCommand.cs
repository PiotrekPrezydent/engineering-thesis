using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.EnableInstallation;

public record EnableInstallationCommand(Guid InstallationId) : ICommand;

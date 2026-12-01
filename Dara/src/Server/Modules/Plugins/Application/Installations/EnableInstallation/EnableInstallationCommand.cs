using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;

public record EnableInstallationCommand(Guid InstallationId) : ICommand;

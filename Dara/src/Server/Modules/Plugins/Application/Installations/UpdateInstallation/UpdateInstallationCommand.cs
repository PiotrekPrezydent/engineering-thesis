using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.UpdateInstallation;

public record UpdateInstallationCommand(Guid InstallationId, Guid ReleaseId) : ICommand;

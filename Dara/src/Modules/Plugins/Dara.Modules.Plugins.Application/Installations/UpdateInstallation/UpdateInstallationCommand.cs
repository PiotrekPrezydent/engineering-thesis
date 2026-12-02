using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.UpdateInstallation;

public record UpdateInstallationCommand(Guid InstallationId, Guid ReleaseId) : ICommand;

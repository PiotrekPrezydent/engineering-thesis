using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationTarget;

// the consent of the owner of the client to another release
public record ChangeInstallationTargetCommand(Guid InstallationId, Guid ClientId, Guid TargetReleaseId) : ICommand;

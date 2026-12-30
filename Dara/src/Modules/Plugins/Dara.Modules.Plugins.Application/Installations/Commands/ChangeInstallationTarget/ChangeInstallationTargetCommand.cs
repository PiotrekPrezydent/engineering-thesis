using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationTarget;

// the consent of the owner of the client to another release; the caller has to have the right to install the plugin
public record ChangeInstallationTargetCommand(Guid InstallationId, Guid ClientId, Guid TargetReleaseId, Guid TargetDocumentationId) : ICommand;

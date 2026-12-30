using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.AcceptDocumentation;

// the consent of the owner of the client to another documentation of the release the installation targets
public record AcceptDocumentationCommand(Guid InstallationId, Guid ClientId, Guid DocumentationId) : ICommand;

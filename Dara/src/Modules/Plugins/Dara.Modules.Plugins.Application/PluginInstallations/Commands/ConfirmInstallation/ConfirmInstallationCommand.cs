using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ConfirmInstallation;

// from the client device after it downloaded the release and checked its hash
public record ConfirmInstallationCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId, string Hash) : ICommand;

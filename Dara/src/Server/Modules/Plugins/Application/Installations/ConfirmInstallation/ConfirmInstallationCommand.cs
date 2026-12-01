using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.ConfirmInstallation;

// from the client device after it downloaded the release and checked its hash
public record ConfirmInstallationCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId, string Hash) : ICommand;

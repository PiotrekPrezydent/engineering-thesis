using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.Commands.ReportInstallationFailure;

// from the client device when the release could not be installed
public record ReportInstallationFailureCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId, string Reason) : ICommand;

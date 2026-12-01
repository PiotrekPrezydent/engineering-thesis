using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Installations.ReportInstallationFailure;

// from the client device when the release could not be installed
public record ReportInstallationFailureCommand(Guid ClientId, Guid InstallationId, Guid ReleaseId, string Reason) : ICommand;

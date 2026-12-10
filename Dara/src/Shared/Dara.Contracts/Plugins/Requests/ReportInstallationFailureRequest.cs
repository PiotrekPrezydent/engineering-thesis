namespace Dara.Contracts.Plugins.Requests;

public record ReportInstallationFailureRequest(Guid ReleaseId, string Reason);

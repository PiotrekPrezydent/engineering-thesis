namespace Dara.Contracts.Plugins;

public record ReportFailureRequest(Guid ReleaseId, string Reason);

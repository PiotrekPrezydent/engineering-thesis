namespace Dara.Shared.Contracts.Plugins;

public record ReportFailureRequest(Guid ReleaseId, string Reason);

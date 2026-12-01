namespace Dara.Shared.Contracts.Notifications;

// the approved plan ended: Completed, Failed (with the reason of the first failed step) or Cancelled by the author
public record AgentRunEndedNotification(Guid AgentRunId, Guid GroupId, string Status, string? FailureReason);

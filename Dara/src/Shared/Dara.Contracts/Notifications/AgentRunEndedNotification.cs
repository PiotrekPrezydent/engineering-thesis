namespace Dara.Contracts.Notifications;

// Status is Completed, Failed or Cancelled of AgentRunStatuses
public record AgentRunEndedNotification(Guid AgentRunId, string Status, string? FailureReason);

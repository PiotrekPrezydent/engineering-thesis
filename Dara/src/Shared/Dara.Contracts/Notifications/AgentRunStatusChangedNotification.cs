namespace Dara.Contracts.Notifications;

// the plan was approved (Executing) or rejected (Rejected), see AgentRunStatuses
public record AgentRunStatusChangedNotification(Guid AgentRunId, string Status);

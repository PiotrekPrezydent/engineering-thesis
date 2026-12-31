namespace Dara.Contracts.Notifications;

// the plan was approved (Executing) or rejected (Rejected); a participant learns here also that there is no plan
// (PlanGenerationFailed), see AgentRunStatuses
public record AgentRunStatusChangedNotification(Guid AgentRunId, string Status);

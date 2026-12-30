namespace Dara.Contracts.Notifications;

// the plan waits for the decision of the author, who reads it with the run
public record ExecutionPlanCreatedNotification(Guid AgentRunId);

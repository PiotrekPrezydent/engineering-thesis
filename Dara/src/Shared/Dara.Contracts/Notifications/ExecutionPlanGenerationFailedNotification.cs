namespace Dara.Contracts.Notifications;

public record ExecutionPlanGenerationFailedNotification(Guid AgentRunId, Guid GroupId, string Reason);

namespace Dara.Contracts.Notifications;

// the reason never has the api key
public record ExecutionPlanGenerationFailedNotification(Guid AgentRunId, string Reason);

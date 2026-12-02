namespace Dara.Contracts.Notifications;

public record AgentRunRejectedNotification(Guid AgentRunId, Guid GroupId);

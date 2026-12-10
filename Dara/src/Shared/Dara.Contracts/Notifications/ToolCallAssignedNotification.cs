namespace Dara.Contracts.Notifications;

// a call waits for this client, which reads all its waiting calls over http
public record ToolCallAssignedNotification(Guid ToolCallId, Guid? AgentRunId);

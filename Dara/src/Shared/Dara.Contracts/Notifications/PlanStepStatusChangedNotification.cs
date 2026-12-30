namespace Dara.Contracts.Notifications;

// Status is one of PlanStepStatuses
public record PlanStepStatusChangedNotification(Guid AgentRunId, Guid ToolCallId, int Number, string Status);

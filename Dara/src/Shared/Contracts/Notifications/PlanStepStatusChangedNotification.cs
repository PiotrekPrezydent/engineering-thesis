namespace Dara.Shared.Contracts.Notifications;

// a step of an approved plan changed its state: Sent, Running, Completed, Failed, TimedOut or Cancelled
public record PlanStepStatusChangedNotification(Guid AgentRunId, Guid GroupId, Guid StepId, int Number, string Status);

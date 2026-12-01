namespace Dara.Shared.Contracts.StateSnapshots;

// a step of a run with its state: Pending, Sent, Running, Completed, Failed, TimedOut or Cancelled; once sent, the values
// that went to the client, once ended, the result or the reason
public record AgentRunStepSnapshot(
    Guid StepId,
    int Number,
    Guid ParticipantId,
    string ParticipantName,
    Guid ToolId,
    string FunctionName,
    string ArgumentsJson,
    string Status,
    string? SentArgumentsJson,
    string? ResultJson,
    string? FailureReason,
    DateTime? SentAt,
    DateTime? EndedAt);

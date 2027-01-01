namespace Dara.Contracts.Groups.Responses;

// Status is one of PlanStepStatuses; ArgumentsJson is what the author approves, with {{result:N}} for results of earlier
// steps, SentArgumentsJson has the values that went to the executor; ExecutorName has a part of the id when another device of
// the group has the same name, ExecutorIsMine is true for a device of the account that reads
public record PlanStepResponse(
    Guid ToolCallId,
    int Number,
    Guid ExecutorId,
    string ExecutorName,
    bool ExecutorIsMine,
    Guid InstallationId,
    string MethodKey,
    string ArgumentsJson,
    string Status,
    string? SentArgumentsJson,
    string? ResultJson,
    string? FailureReason);

namespace Dara.Contracts.Groups.Responses;

// Status is one of PlanStepStatuses; ArgumentsJson is what the author approves, with {{result:N}} for results of earlier
// steps, SentArgumentsJson has the values that went to the executor
public record PlanStepResponse(
    Guid ToolCallId,
    int Number,
    Guid ExecutorId,
    string ExecutorName,
    Guid InstallationId,
    string MethodKey,
    string ArgumentsJson,
    string Status,
    string? SentArgumentsJson,
    string? ResultJson,
    string? FailureReason);

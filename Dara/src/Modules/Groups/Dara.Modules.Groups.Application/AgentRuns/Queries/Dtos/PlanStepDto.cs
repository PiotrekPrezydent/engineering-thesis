namespace Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

// the arguments as the model wrote them; the sent values, the result and the error come from the tool call of the step;
// ExecutorIsMine for a device of the account that reads
public record PlanStepDto(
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

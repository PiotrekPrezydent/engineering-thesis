namespace Dara.Contracts.Groups.Responses;

// Status is one of AgentRunStatuses, CallCount is the number of tool calls in the plan
public record AgentRunSummaryResponse(
    Guid AgentRunId,
    Guid GroupId,
    Guid AuthorId,
    string Prompt,
    string Status,
    string? FailureReason,
    DateTime StartedAt,
    DateTime? EndedAt,
    int CallCount);

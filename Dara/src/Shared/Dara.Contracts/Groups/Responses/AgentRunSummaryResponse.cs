namespace Dara.Contracts.Groups.Responses;

// Status is one of AgentRunStatuses, StepCount is the number of steps in the plan
public record AgentRunSummaryResponse(
    Guid AgentRunId,
    Guid GroupId,
    Guid AuthorId,
    string Prompt,
    string Status,
    string? FailureReason,
    DateTime StartedAt,
    DateTime? EndedAt,
    int StepCount);

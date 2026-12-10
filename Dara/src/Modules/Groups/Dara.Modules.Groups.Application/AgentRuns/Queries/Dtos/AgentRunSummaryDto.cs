namespace Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

// a run without its steps, StepCount is 0 while there is no plan
public record AgentRunSummaryDto(
    Guid AgentRunId,
    Guid GroupId,
    Guid AuthorId,
    string Prompt,
    string Status,
    string? FailureReason,
    DateTime StartedAt,
    DateTime? EndedAt,
    int StepCount);

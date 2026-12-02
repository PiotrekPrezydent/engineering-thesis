namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAuthorAgentRuns;

// a run without its steps, StepCount is 0 while there is no plan
public record AuthorAgentRunDto(
    Guid AgentRunId,
    Guid GroupId,
    string Prompt,
    string Status,
    string? FailureReason,
    DateTime StartedAt,
    DateTime? EndedAt,
    int StepCount);

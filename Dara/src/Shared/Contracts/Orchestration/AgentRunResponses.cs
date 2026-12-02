namespace Dara.Shared.Contracts.Orchestration;

// what the panel reads in the list of the agent runs a client authored, the steps come with one run
public record AgentRunSummaryResponse(Guid AgentRunId, Guid GroupId, string Prompt, string Status, string? FailureReason, DateTime StartedAt,
    DateTime? EndedAt, int StepCount);

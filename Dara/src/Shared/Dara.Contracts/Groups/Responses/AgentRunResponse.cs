namespace Dara.Contracts.Groups.Responses;

// Status is one of AgentRunStatuses; the participants and the tools are frozen at the start of the run. The participants
// read it too, so the endpoint and the system prompt of the configuration are not here
public record AgentRunResponse(
    Guid AgentRunId,
    Guid GroupId,
    Guid AuthorId,
    Guid MessageId,
    string Prompt,
    string Status,
    string? FailureReason,
    Guid AgentConfigurationId,
    string ProviderName,
    string ModelName,
    DateTime StartedAt,
    DateTime? EndedAt,
    IReadOnlyList<Guid> ParticipantIds,
    IReadOnlyList<RunToolResponse> Tools,
    // empty before the plan and when the model answered with text
    IReadOnlyList<PlanStepResponse> Steps,
    string? Summary,
    long InputTokens,
    long OutputTokens);

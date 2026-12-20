namespace Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;

// the participants and the tools are frozen at the start; steps are empty before the plan and when the model answered with text;
// the answer template comes with the plan, the answer is the template filled with the results after the last step
public record AgentRunDto(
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
    long InputTokens,
    long OutputTokens,
    DateTime StartedAt,
    DateTime? EndedAt,
    List<Guid> ParticipantIds,
    List<RunToolDto> Tools,
    List<PlanStepDto> Steps,
    string? AnswerTemplate,
    string? Answer);

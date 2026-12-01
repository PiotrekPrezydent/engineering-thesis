namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.GetAgentRun;

public record AgentRunDto(
    Guid AgentRunId,
    Guid GroupId,
    Guid AuthorId,
    Guid MessageId,
    string Prompt,
    string Status,
    string? FailureReason,
    DateTime StartedAt,
    DateTime? EndedAt,
    List<PlanStepDto> Steps);

// a step with the arguments as the model wrote them and, once sent, the values that went to the client
public record PlanStepDto(
    Guid StepId,
    int Number,
    Guid ParticipantId,
    string ParticipantName,
    Guid ToolId,
    string FunctionName,
    string ArgumentsJson,
    string Status,
    string? SentArgumentsJson,
    string? ResultJson,
    string? FailureReason,
    DateTime? SentAt,
    DateTime? EndedAt);

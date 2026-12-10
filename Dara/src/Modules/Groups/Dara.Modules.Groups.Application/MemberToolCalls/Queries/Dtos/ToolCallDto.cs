namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

// the arguments are the values sent to the executor; the result only for a completed call
public record ToolCallDto(
    Guid ToolCallId,
    Guid? AgentRunId,
    Guid MemberId,
    string MemberName,
    Guid InstallationId,
    string MethodKey,
    string ArgumentsJson,
    string Status,
    string? ResultJson,
    string? FailureReason,
    DateTime CreatedAt,
    DateTime? EndedAt);

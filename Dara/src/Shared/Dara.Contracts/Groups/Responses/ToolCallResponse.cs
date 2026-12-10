namespace Dara.Contracts.Groups.Responses;

// Status is one of ToolCallStatuses, the member runs the call
public record ToolCallResponse(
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

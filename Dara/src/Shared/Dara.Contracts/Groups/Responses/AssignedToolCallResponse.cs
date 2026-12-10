namespace Dara.Contracts.Groups.Responses;

// the client finds the method in its manifest by InstallationId and MethodKey
public record AssignedToolCallResponse(
    Guid ToolCallId,
    Guid? AgentRunId,
    Guid InstallationId,
    string MethodKey,
    string ArgumentsJson);

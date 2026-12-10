namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

// the installation and the method key point at the method in the manifest of the client, two installations may have the same
// method; the arguments are the values to send
public record AssignedToolCallDto(Guid ToolCallId, Guid? AgentRunId, Guid InstallationId, string MethodKey, string ArgumentsJson);

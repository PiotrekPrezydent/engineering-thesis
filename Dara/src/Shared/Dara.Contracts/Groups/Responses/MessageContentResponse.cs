namespace Dara.Contracts.Groups.Responses;

// Kind is one of MessageContentKinds and says which of the other fields is filled; the plan, the result of a call and
// the end of a run are read by the id
public record MessageContentResponse(string Kind, string? Text, Guid? MemberId, Guid? AgentRunId, Guid? ToolCallId);

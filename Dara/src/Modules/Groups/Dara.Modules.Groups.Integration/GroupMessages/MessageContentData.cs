namespace Dara.Modules.Groups.Integration.GroupMessages;

// Kind is Text, MemberJoined, MemberLeft, MemberRemoved, PlanProposed, ToolCallEnded or RunEnded and says which of the other fields is filled
public record MessageContentData(string Kind, string? Text, Guid? MemberId, Guid? AgentRunId, Guid? ToolCallId);

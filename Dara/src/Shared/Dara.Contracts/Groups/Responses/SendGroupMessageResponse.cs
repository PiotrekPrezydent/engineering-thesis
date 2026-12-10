namespace Dara.Contracts.Groups.Responses;

// AgentRunId only for a prompt, its plan comes later
public record SendGroupMessageResponse(Guid MessageId, Guid? AgentRunId);

namespace Dara.Contracts.Groups.Responses;

// Channel is one of MessageChannels; AgentRunId only for a prompt, the run it started
public record GroupMessageResponse(
    Guid MessageId,
    string Channel,
    MessageAuthorResponse Author,
    MessageContentResponse Content,
    DateTime SentAt,
    Guid? AgentRunId);

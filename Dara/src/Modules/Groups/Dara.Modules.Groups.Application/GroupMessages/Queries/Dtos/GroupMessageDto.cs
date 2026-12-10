namespace Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;

// Channel is Chat or Agent; AgentRunId only for a prompt, the run it started
public record GroupMessageDto(Guid MessageId, string Channel, MessageAuthorDto Author, MessageContentDto Content, DateTime SentAt,
    Guid? AgentRunId);

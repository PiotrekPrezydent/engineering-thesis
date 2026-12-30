using Dara.Contracts.Groups.Responses;

namespace Dara.Contracts.Notifications;

// Channel is one of MessageChannels; AgentRunId only for a prompt, the run it started
public record GroupMessageReceivedNotification(
    Guid MessageId,
    Guid GroupId,
    string Channel,
    MessageAuthorResponse Author,
    MessageContentResponse Content,
    Guid? AgentRunId);

using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.GroupMessages;

// Channel is Chat or Agent; AgentRunId only for a prompt, the run it started; member ids are the members who get it
public record GroupMessageSentIntegrationEvent : IntegrationEventBase
{
    public Guid MessageId { get; init; }
    public Guid GroupId { get; init; }
    public string Channel { get; init; }
    public MessageAuthorData Author { get; init; }
    public MessageContentData Content { get; init; }
    public Guid? AgentRunId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public GroupMessageSentIntegrationEvent(Guid eventId, DateTime occurredOn, Guid messageId, Guid groupId, string channel,
        MessageAuthorData author, MessageContentData content, Guid? agentRunId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        MessageId = messageId;
        GroupId = groupId;
        Channel = channel;
        Author = author;
        Content = content;
        AgentRunId = agentRunId;
        MemberIds = memberIds;
    }
}

using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.GroupMessages.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.GroupMessages;

// a trace of what was said or happened in a group, it never changes; only a group makes messages
public class GroupMessage : Entity, IAggregateRoot
{
    public GroupMessageId Id { get; private set; }

    public GroupId GroupId { get; private set; }

    public MessageChannel Channel { get; private set; }

    public MessageAuthor Author { get; private set; }

    public MessageContent Content { get; private set; }

    public DateTime SentAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private GroupMessage() { }
#pragma warning restore CS8618

    private GroupMessage(GroupMessageId id, GroupId groupId, MessageChannel channel, MessageAuthor author, MessageContent content,
        IReadOnlyList<MemberId> memberIds, DateTime now)
    {
        Id = id;
        GroupId = groupId;
        Channel = channel;
        Author = author;
        Content = content;
        SentAt = now;

        AddDomainEvent(new GroupMessageSentDomainEvent(Id, GroupId, Channel, Author, Content, memberIds));
    }

    // member ids are the members now, they are told about the message
    internal static GroupMessage Create(GroupMessageId id, GroupId groupId, MessageChannel channel, MessageAuthor author,
        MessageContent content, IReadOnlyList<MemberId> memberIds, DateTime now)
    {
        return new GroupMessage(id, groupId, channel, author, content, memberIds, now);
    }
}

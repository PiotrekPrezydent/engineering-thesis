using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.GroupMessages.Events;

// for the members only, the run of a prompt starts in the command that sent it
public record GroupMessageSentDomainEvent(GroupMessageId MessageId, GroupId GroupId, MessageChannel Channel, MessageAuthor Author,
    MessageContent Content, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

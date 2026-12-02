using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.GroupMessages.Events;

public record GroupMessageAddedDomainEvent(GroupMessageId MessageId, GroupId GroupId, MemberId AuthorId, string Content) : DomainEventBase;
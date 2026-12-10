using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberJoinedGroup;

public record MemberJoinedGroupNotification : DomainEventNotificationBase<MemberJoinedGroupDomainEvent>
{
    public MemberJoinedGroupNotification(Guid notificationId, MemberJoinedGroupDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;

public record MemberRemovedFromGroupNotification : DomainEventNotificationBase<MemberRemovedFromGroupDomainEvent>
{
    public MemberRemovedFromGroupNotification(Guid notificationId, MemberRemovedFromGroupDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

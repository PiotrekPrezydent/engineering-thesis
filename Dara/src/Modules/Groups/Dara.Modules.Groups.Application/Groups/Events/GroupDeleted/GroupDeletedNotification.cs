using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;

public record GroupDeletedNotification : DomainEventNotificationBase<GroupDeletedDomainEvent>
{
    public GroupDeletedNotification(Guid notificationId, GroupDeletedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

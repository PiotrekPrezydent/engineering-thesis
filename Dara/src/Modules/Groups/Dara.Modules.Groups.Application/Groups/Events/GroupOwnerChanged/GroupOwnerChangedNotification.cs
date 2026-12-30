using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupOwnerChanged;

public record GroupOwnerChangedNotification : DomainEventNotificationBase<GroupOwnerChangedDomainEvent>
{
    public GroupOwnerChangedNotification(Guid notificationId, GroupOwnerChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

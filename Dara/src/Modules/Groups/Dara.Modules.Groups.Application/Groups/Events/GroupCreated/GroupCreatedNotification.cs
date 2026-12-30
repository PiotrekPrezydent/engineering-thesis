using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupCreated;

public record GroupCreatedNotification : DomainEventNotificationBase<GroupCreatedDomainEvent>
{
    public GroupCreatedNotification(Guid notificationId, GroupCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupRenamed;

public record GroupRenamedNotification : DomainEventNotificationBase<GroupRenamedDomainEvent>
{
    public GroupRenamedNotification(Guid notificationId, GroupRenamedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

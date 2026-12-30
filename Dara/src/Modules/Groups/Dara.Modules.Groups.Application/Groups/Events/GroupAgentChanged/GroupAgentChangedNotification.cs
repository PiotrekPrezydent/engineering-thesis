using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.Groups.Events;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupAgentChanged;

public record GroupAgentChangedNotification : DomainEventNotificationBase<GroupAgentChangedDomainEvent>
{
    public GroupAgentChangedNotification(Guid notificationId, GroupAgentChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

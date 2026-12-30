using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Domain.AgentOwners.Events;

namespace Dara.Modules.Groups.Application.AgentOwners.Events.AgentConfigurationRemoved;

public record AgentConfigurationRemovedNotification : DomainEventNotificationBase<AgentConfigurationRemovedDomainEvent>
{
    public AgentConfigurationRemovedNotification(Guid notificationId, AgentConfigurationRemovedDomainEvent domainEvent)
        : base(notificationId, domainEvent)
    {
    }
}

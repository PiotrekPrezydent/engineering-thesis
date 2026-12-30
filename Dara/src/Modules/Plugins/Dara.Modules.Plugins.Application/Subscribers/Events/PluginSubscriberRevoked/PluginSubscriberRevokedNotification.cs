using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Subscribers.Events;

namespace Dara.Modules.Plugins.Application.Subscribers.Events.PluginSubscriberRevoked;

public record PluginSubscriberRevokedNotification : DomainEventNotificationBase<PluginSubscriberRevokedDomainEvent>
{
    public PluginSubscriberRevokedNotification(Guid notificationId, PluginSubscriberRevokedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

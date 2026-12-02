using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Cascades.RemovePluginFromClient;

public record PluginRemovedFromCollectionNotification : DomainEventNotificationBase<PluginRemovedFromCollectionDomainEvent>
{
    public PluginRemovedFromCollectionNotification(Guid notificationId, PluginRemovedFromCollectionDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

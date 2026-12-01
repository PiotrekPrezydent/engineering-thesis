using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemovePluginFromClient;

public record PluginRemovedFromCollectionNotification : DomainEventNotificationBase<PluginRemovedFromCollectionDomainEvent>
{
    public PluginRemovedFromCollectionNotification(Guid notificationId, PluginRemovedFromCollectionDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

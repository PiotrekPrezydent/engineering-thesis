using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Plugins.Events;

public record PluginRemovedNotification : DomainEventNotificationBase<PluginRemovedDomainEvent>
{
    public PluginRemovedNotification(Guid notificationId, PluginRemovedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

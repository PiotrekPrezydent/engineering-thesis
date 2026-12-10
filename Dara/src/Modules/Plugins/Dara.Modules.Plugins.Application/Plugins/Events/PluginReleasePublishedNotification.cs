using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Plugins.Events;

public record PluginReleasePublishedNotification : DomainEventNotificationBase<PluginReleasePublishedDomainEvent>
{
    public PluginReleasePublishedNotification(Guid notificationId, PluginReleasePublishedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginCreated;

public record PluginCreatedNotification : DomainEventNotificationBase<PluginCreatedDomainEvent>
{
    public PluginCreatedNotification(Guid notificationId, PluginCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

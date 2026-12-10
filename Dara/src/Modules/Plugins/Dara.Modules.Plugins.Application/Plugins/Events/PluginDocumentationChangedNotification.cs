using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Plugins.Events;

public record PluginDocumentationChangedNotification : DomainEventNotificationBase<PluginDocumentationChangedDomainEvent>
{
    public PluginDocumentationChangedNotification(Guid notificationId, PluginDocumentationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

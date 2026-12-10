using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginDocumentationChanged;

public record PluginDocumentationChangedNotification : DomainEventNotificationBase<PluginDocumentationChangedDomainEvent>
{
    public PluginDocumentationChangedNotification(Guid notificationId, PluginDocumentationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

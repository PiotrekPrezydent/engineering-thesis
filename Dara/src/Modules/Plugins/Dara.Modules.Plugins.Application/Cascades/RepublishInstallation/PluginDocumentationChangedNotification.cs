using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Modules.Plugins.Application.Cascades.RepublishInstallation;

public record PluginDocumentationChangedNotification : DomainEventNotificationBase<PluginDocumentationChangedDomainEvent>
{
    public PluginDocumentationChangedNotification(Guid notificationId, PluginDocumentationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

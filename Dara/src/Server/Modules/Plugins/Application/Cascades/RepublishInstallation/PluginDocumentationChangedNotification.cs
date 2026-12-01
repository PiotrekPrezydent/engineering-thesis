using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RepublishInstallation;

public record PluginDocumentationChangedNotification : DomainEventNotificationBase<PluginDocumentationChangedDomainEvent>
{
    public PluginDocumentationChangedNotification(Guid notificationId, PluginDocumentationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

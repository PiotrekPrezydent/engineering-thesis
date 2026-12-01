using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.Plugins.Events;

namespace Dara.Server.Modules.Plugins.Application.Cascades.AutoUpdateInstallation;

public record PluginReleasePublishedNotification : DomainEventNotificationBase<PluginReleasePublishedDomainEvent>
{
    public PluginReleasePublishedNotification(Guid notificationId, PluginReleasePublishedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

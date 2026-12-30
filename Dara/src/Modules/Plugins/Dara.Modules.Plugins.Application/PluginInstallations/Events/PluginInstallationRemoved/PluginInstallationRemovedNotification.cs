using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationRemoved;

public record PluginInstallationRemovedNotification : DomainEventNotificationBase<PluginInstallationRemovedDomainEvent>
{
    public PluginInstallationRemovedNotification(Guid notificationId, PluginInstallationRemovedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;

namespace Dara.Modules.Plugins.Application.Installations.Events;

public record PluginInstallationChangedNotification : DomainEventNotificationBase<PluginInstallationChangedDomainEvent>
{
    public PluginInstallationChangedNotification(Guid notificationId, PluginInstallationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

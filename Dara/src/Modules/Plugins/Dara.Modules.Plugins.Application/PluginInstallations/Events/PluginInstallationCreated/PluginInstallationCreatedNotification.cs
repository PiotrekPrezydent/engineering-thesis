using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationCreated;

public record PluginInstallationCreatedNotification : DomainEventNotificationBase<PluginInstallationCreatedDomainEvent>
{
    public PluginInstallationCreatedNotification(Guid notificationId, PluginInstallationCreatedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

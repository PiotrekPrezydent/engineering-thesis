using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations.Events;

namespace Dara.Server.Modules.Plugins.Application.Installations.PublishInstallationState;

public record PluginInstallationChangedNotification : DomainEventNotificationBase<PluginInstallationChangedDomainEvent>
{
    public PluginInstallationChangedNotification(Guid notificationId, PluginInstallationChangedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

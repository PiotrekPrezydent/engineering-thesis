using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerRemoved;

public record StorageServerRemovedNotification : DomainEventNotificationBase<StorageServerRemovedDomainEvent>
{
    public StorageServerRemovedNotification(Guid notificationId, StorageServerRemovedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

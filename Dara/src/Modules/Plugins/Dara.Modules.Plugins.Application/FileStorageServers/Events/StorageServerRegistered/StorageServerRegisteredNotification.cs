using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers.Events;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerRegistered;

public record StorageServerRegisteredNotification : DomainEventNotificationBase<StorageServerRegisteredDomainEvent>
{
    public StorageServerRegisteredNotification(Guid notificationId, StorageServerRegisteredDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

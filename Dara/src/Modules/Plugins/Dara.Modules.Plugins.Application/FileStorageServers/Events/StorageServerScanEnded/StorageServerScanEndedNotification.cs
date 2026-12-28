using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.StorageServerScans.Events;

namespace Dara.Modules.Plugins.Application.FileStorageServers.Events.StorageServerScanEnded;

public record StorageServerScanEndedNotification : DomainEventNotificationBase<StorageServerScanEndedDomainEvent>
{
    public StorageServerScanEndedNotification(Guid notificationId, StorageServerScanEndedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

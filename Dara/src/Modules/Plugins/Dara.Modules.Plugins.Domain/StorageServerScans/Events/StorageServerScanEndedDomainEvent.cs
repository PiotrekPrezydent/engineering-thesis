using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.StorageServerScans.Events;

// also when the scan failed
public record StorageServerScanEndedDomainEvent(FileStorageServerId StorageServerId) : DomainEventBase;

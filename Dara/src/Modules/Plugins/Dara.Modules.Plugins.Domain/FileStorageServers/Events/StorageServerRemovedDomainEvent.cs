using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Events;

// every relation of the server goes, granted ones too
public record StorageServerRemovedDomainEvent(FileStorageServerId StorageServerId) : DomainEventBase;

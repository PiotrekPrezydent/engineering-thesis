using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Events;

// a new file storage server; OwnerId: the account that owns it, none for the default server of the system
public record StorageServerCreatedDomainEvent(FileStorageServerId StorageServerId, UserId? OwnerId) : DomainEventBase;

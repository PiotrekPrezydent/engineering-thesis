using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.FileStorageServers.Events;

// the account owns the server from now on
public record StorageServerRegisteredDomainEvent(FileStorageServerId StorageServerId, UserId OwnerId) : DomainEventBase;

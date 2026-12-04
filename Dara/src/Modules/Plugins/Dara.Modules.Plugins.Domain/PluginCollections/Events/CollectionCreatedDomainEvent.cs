using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.PluginCollections.Events;

// the collection and the server its releases lie on (its parent in the graph of relations)
public record CollectionCreatedDomainEvent(PluginCollectionId CollectionId, UserId CreatorId, FileStorageServerId StorageServerId) : DomainEventBase;

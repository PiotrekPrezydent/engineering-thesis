using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.PluginCollections.Events;

public record CollectionCreatedDomainEvent(PluginCollectionId CollectionId, UserId CreatorId) : DomainEventBase;

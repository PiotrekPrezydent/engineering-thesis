using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Plugins.Domain.Common;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections.Events;

public record CollectionCreatedDomainEvent(PluginCollectionId CollectionId, UserId CreatorId) : DomainEventBase;

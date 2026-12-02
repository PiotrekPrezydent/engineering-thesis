using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;

// every client of the account loses the plugins of the collection after the save
public record CollectionUnsubscribedDomainEvent(UserId UserId, PluginCollectionId CollectionId) : DomainEventBase;

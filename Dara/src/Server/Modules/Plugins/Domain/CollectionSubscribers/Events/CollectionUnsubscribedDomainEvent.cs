using Dara.Server.BuildingBlocks.Domain.Events;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Events;

// every client of the account loses the plugins of the collection after the save
public record CollectionUnsubscribedDomainEvent(UserId UserId, PluginCollectionId CollectionId) : DomainEventBase;

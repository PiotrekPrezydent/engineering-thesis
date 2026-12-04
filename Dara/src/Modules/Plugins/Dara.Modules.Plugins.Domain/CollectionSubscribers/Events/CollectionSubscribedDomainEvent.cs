using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;

// the account reads the collection from now on (published as a relation after the save)
public record CollectionSubscribedDomainEvent(UserId UserId, PluginCollectionId CollectionId) : DomainEventBase;

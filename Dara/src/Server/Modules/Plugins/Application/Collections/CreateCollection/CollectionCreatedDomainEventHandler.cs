using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Events;

namespace Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;

// runs in the same save as the collection: the creator subscribes at once, even before the account event is processed
public class CollectionCreatedDomainEventHandler : IDomainEventHandler<CollectionCreatedDomainEvent>
{
    private readonly ICollectionSubscriberRepository _subscribers;
    private readonly IPluginCollectionRepository _collections;

    public CollectionCreatedDomainEventHandler(ICollectionSubscriberRepository subscribers, IPluginCollectionRepository collections)
    {
        _subscribers = subscribers;
        _collections = collections;
    }

    public async Task HandleAsync(CollectionCreatedDomainEvent domainEvent)
    {
        var subscriber = await _subscribers.FindByIdAsync(domainEvent.CreatorId);
        if (subscriber is null)
        {
            var defaults = await _collections.GetDefaultAsync();
            subscriber = CollectionSubscriber.Create(domainEvent.CreatorId, defaults.Select(c => c.Id).ToList());
            await _subscribers.AddAsync(subscriber);
        }

        if (!subscriber.IsSubscribed(domainEvent.CollectionId))
        {
            subscriber.Subscribe(await _collections.GetByIdAsync(domainEvent.CollectionId));
        }
    }
}

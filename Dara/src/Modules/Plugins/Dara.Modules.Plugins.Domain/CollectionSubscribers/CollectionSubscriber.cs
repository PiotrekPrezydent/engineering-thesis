using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Rules;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.CollectionSubscribers;

// collections one account chose to use, its id is the user id from identity
public class CollectionSubscriber : Entity, IAggregateRoot
{
    public UserId Id { get; private set; }

    public IReadOnlyList<Subscription> Subscriptions => _subscriptions.AsReadOnly();
    private List<Subscription> _subscriptions;

    // ef core fills the properties
#pragma warning disable CS8618
    private CollectionSubscriber() { }
#pragma warning restore CS8618

    private CollectionSubscriber(UserId userId, IReadOnlyList<PluginCollectionId> defaultCollections)
    {
        Id = userId;
        _subscriptions = defaultCollections.Distinct().Select(c => new Subscription(c)).ToList();
        foreach (var subscription in _subscriptions)
            AddDomainEvent(new CollectionSubscribedDomainEvent(Id, subscription.CollectionId));
    }

    // on NewUserCreatedIntegrationEvent, with every default collection
    public static CollectionSubscriber Create(UserId userId, IReadOnlyList<PluginCollectionId> defaultCollections)
    {
        return new CollectionSubscriber(userId, defaultCollections);
    }

    public bool IsSubscribed(PluginCollectionId collectionId)
    {
        return _subscriptions.Any(s => s.CollectionId == collectionId);
    }

    // every collection may be subscribed; the subscription lets the account and its clients read it (ADR-0035)
    public void Subscribe(PluginCollection collection)
    {
        CheckRule(new CollectionCannotBeSubscribedTwiceRule(_subscriptions, collection.Id));

        _subscriptions.Add(new Subscription(collection.Id));

        AddDomainEvent(new CollectionSubscribedDomainEvent(Id, collection.Id));
    }

    // plugins of the collection leave every client of this account by internal commands
    public void Unsubscribe(PluginCollectionId collectionId)
    {
        CheckRule(new CollectionMustBeSubscribedRule(_subscriptions, collectionId));

        _subscriptions.RemoveAll(s => s.CollectionId == collectionId);

        AddDomainEvent(new CollectionUnsubscribedDomainEvent(Id, collectionId));
    }
}

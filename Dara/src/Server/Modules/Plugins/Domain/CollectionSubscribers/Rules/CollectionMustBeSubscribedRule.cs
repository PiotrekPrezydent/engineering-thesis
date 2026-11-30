using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Rules;

public class CollectionMustBeSubscribedRule : IBuisnessRule
{
    private readonly IReadOnlyList<Subscription> _subscriptions;
    private readonly PluginCollectionId _collectionId;

    public CollectionMustBeSubscribedRule(IReadOnlyList<Subscription> subscriptions, PluginCollectionId collectionId)
    {
        _subscriptions = subscriptions;
        _collectionId = collectionId;
    }

    public string Message => "Collection is not subscribed";

    public bool IsBroken()
    {
        return _subscriptions.All(s => s.CollectionId != _collectionId);
    }
}

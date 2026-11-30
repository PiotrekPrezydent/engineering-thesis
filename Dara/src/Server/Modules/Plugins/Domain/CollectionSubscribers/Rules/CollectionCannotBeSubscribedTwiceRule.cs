using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Rules;

public class CollectionCannotBeSubscribedTwiceRule : IBuisnessRule
{
    private readonly IReadOnlyList<Subscription> _subscriptions;
    private readonly PluginCollectionId _collectionId;

    public CollectionCannotBeSubscribedTwiceRule(IReadOnlyList<Subscription> subscriptions, PluginCollectionId collectionId)
    {
        _subscriptions = subscriptions;
        _collectionId = collectionId;
    }

    public string Message => "Collection is already subscribed";

    public bool IsBroken()
    {
        return _subscriptions.Any(s => s.CollectionId == _collectionId);
    }
}

using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Rules;

public class PluginMustComeFromSubscribedCollectionRule : IBuisnessRule
{
    private readonly CollectionSubscriber _owner;
    private readonly PluginCollectionId _collectionId;

    public PluginMustComeFromSubscribedCollectionRule(CollectionSubscriber owner, PluginCollectionId collectionId)
    {
        _owner = owner;
        _collectionId = collectionId;
    }

    public string Message => "Plugin must come from a collection the client's owner subscribes";

    public bool IsBroken()
    {
        return !_owner.IsSubscribed(_collectionId);
    }
}

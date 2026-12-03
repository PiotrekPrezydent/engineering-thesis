using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.PluginCollections;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// the collection of the plugin decides where a new release is stored, not any collection
public class ReleaseMustBeStoredByPluginCollectionRule : IBuisnessRule
{
    private readonly PluginCollectionId _pluginCollectionId;
    private readonly PluginCollectionId _collectionId;

    public ReleaseMustBeStoredByPluginCollectionRule(PluginCollectionId pluginCollectionId, PluginCollectionId collectionId)
    {
        _pluginCollectionId = pluginCollectionId;
        _collectionId = collectionId;
    }

    public string Message => "Release must be stored by the collection of its plugin";

    public bool IsBroken()
    {
        return _pluginCollectionId != _collectionId;
    }
}

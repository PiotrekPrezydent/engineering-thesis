using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections.Rules;

// names differing only in letter case look the same in the panel; a removed plugin frees its name
public class PluginNameMustBeUniqueInCollectionRule : IBuisnessRule
{
    private readonly IReadOnlyList<Plugin> _collectionPlugins;
    private readonly string _name;

    public PluginNameMustBeUniqueInCollectionRule(IReadOnlyList<Plugin> collectionPlugins, string name)
    {
        _collectionPlugins = collectionPlugins;
        _name = name;
    }

    public string Message => "Collection already has a plugin with this name";

    public bool IsBroken()
    {
        return _collectionPlugins.Any(p => !p.IsRemoved && string.Equals(p.Name, _name.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginCollections.Rules;

public class CollectionNameMustBeProvidedRule : IBuisnessRule
{
    private readonly string? _name;

    public CollectionNameMustBeProvidedRule(string? name)
    {
        _name = name;
    }

    public string Message => "Collection name must be provided";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_name);
    }
}

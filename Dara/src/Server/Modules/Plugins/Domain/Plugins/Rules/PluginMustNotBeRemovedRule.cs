using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

public class PluginMustNotBeRemovedRule : IBuisnessRule
{
    private readonly bool _isRemoved;

    public PluginMustNotBeRemovedRule(bool isRemoved)
    {
        _isRemoved = isRemoved;
    }

    public string Message => "Plugin was removed from its collection";

    public bool IsBroken()
    {
        return _isRemoved;
    }
}

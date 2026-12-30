namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

public class PluginMustNotBeRemovedRule : IBusinessRule
{
    private readonly bool _isRemoved;

    public PluginMustNotBeRemovedRule(bool isRemoved)
    {
        _isRemoved = isRemoved;
    }

    public string Message => "Plugin was removed";

    public bool IsBroken()
    {
        return _isRemoved;
    }
}

using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

public class PluginMustBeEnabledToChangeFunctionsRule : IBuisnessRule
{
    private readonly bool _isEnabled;

    public PluginMustBeEnabledToChangeFunctionsRule(bool isEnabled)
    {
        _isEnabled = isEnabled;
    }

    public string Message => "Plugin must be enabled to change its functions";

    public bool IsBroken()
    {
        return !_isEnabled;
    }
}

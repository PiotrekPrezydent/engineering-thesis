namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

public class PluginMustBeEnabledToChangeFunctionsRule : IBusinessRule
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

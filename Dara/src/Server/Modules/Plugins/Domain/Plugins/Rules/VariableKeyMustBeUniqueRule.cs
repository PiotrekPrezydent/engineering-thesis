using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// keys differing only in letter case look the same in the panel
public class VariableKeyMustBeUniqueRule : IBuisnessRule
{
    private readonly IReadOnlyList<PluginVariable> _variables;
    private readonly string _key;

    public VariableKeyMustBeUniqueRule(IReadOnlyList<PluginVariable> variables, string key)
    {
        _variables = variables;
        _key = key;
    }

    public string Message => "Plugin already has a variable with this key";

    public bool IsBroken()
    {
        return _variables.Any(v => string.Equals(v.Key, _key.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

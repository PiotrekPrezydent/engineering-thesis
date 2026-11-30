using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

public class VariableKeyMustBeProvidedRule : IBuisnessRule
{
    private readonly string? _key;

    public VariableKeyMustBeProvidedRule(string? key)
    {
        _key = key;
    }

    public string Message => "Variable key must be provided";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_key);
    }
}

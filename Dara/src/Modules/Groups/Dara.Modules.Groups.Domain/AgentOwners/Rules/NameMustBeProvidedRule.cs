namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// the owner tells keys and configurations apart only by their names
public class NameMustBeProvidedRule : IBusinessRule
{
    private readonly string? _name;

    public NameMustBeProvidedRule(string? name)
    {
        _name = name;
    }

    public string Message => "Name of an api key or an agent configuration must be provided";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_name);
    }
}

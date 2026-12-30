namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// 1 to 100 characters after trim; the owner tells keys and configurations apart only by their names
public class AgentSettingNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 100;

    private readonly string? _name;

    public AgentSettingNameMustBeValidRule(string? name)
    {
        _name = name;
    }

    public string Message => $"Name of an api key or an agent configuration must have 1 to {MaxLength} characters";

    public bool IsBroken()
    {
        var name = _name?.Trim();
        return string.IsNullOrEmpty(name) || name.Length > MaxLength;
    }
}

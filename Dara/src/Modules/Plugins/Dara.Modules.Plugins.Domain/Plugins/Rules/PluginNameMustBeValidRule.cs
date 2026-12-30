namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// 1 to 100 characters after trim, a name is a part of a unique index
public class PluginNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 100;

    private readonly string? _name;

    public PluginNameMustBeValidRule(string? name)
    {
        _name = name;
    }

    public string Message => $"Plugin name must have 1 to {MaxLength} characters";

    public bool IsBroken()
    {
        var name = _name?.Trim();
        return string.IsNullOrEmpty(name) || name.Length > MaxLength;
    }
}

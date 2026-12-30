namespace Dara.Modules.Groups.Domain.Groups.Rules;

// 1 to 100 characters after trim, no control characters; names need not be unique
public class GroupNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 100;

    private readonly string? _name;

    public GroupNameMustBeValidRule(string? name)
    {
        _name = name;
    }

    public string Message => $"Group name must have 1 to {MaxLength} characters and no control characters";

    public bool IsBroken()
    {
        var name = _name?.Trim();
        return string.IsNullOrEmpty(name) || name.Length > MaxLength || name.Any(char.IsControl);
    }
}

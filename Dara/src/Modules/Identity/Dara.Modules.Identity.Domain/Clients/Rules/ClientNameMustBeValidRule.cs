namespace Dara.Modules.Identity.Domain.Clients.Rules;

// 1 to 50 characters after trim, no control characters; names need not be unique
public class ClientNameMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 50;

    private readonly string? _name;

    public ClientNameMustBeValidRule(string? name)
    {
        _name = name;
    }

    public string Message => $"Client name must have 1 to {MaxLength} characters and no control characters";

    public bool IsBroken()
    {
        var name = _name?.Trim();
        return string.IsNullOrEmpty(name) || name.Length > MaxLength || name.Any(char.IsControl);
    }
}

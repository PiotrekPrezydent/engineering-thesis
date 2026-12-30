namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// 1 to 50 characters after trim; which providers the server knows is checked outside of the domain
public class ModelProviderMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 50;

    private readonly string? _providerName;

    public ModelProviderMustBeValidRule(string? providerName)
    {
        _providerName = providerName;
    }

    public string Message => $"Model provider must have 1 to {MaxLength} characters";

    public bool IsBroken()
    {
        var providerName = _providerName?.Trim();
        return string.IsNullOrEmpty(providerName) || providerName.Length > MaxLength;
    }
}

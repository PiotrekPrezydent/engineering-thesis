namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// checked before the key is encrypted, nobody can tell later what is in the cipher text
public class PlainApiKeyMustBeValidRule : IBusinessRule
{
    public const int MaxLength = 4000;

    private readonly string? _apiKey;

    public PlainApiKeyMustBeValidRule(string? apiKey)
    {
        _apiKey = apiKey;
    }

    public string Message => $"An api key must have 1 to {MaxLength} characters";

    public bool IsBroken()
    {
        return string.IsNullOrWhiteSpace(_apiKey) || _apiKey.Trim().Length > MaxLength;
    }
}

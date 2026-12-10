namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// a key never goes to a provider it was not made for; provider names ignore letter case
public class ApiKeyProviderMustMatchRule : IBusinessRule
{
    private readonly ApiKey _apiKey;
    private readonly string _providerName;

    public ApiKeyProviderMustMatchRule(ApiKey apiKey, string providerName)
    {
        _apiKey = apiKey;
        _providerName = providerName;
    }

    public string Message => $"The api key is for provider {_apiKey.ProviderName}, the configuration uses {_providerName.Trim()}";

    public bool IsBroken()
    {
        return !string.Equals(_apiKey.ProviderName, _providerName.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

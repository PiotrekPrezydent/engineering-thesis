namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// the owner first gives the configurations another key or removes them
public class ApiKeyInUseCannotBeRemovedRule : IBusinessRule
{
    private readonly IReadOnlyList<AgentConfiguration> _configurations;
    private readonly ApiKeyId _apiKeyId;

    public ApiKeyInUseCannotBeRemovedRule(IReadOnlyList<AgentConfiguration> configurations, ApiKeyId apiKeyId)
    {
        _configurations = configurations;
        _apiKeyId = apiKeyId;
    }

    public string Message => "An agent configuration still uses the api key";

    public bool IsBroken()
    {
        return _configurations.Any(c => c.ApiKeyId == _apiKeyId);
    }
}

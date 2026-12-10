namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// a key of another account looks like one that does not exist
public class ApiKeyMustExistRule : IBusinessRule
{
    private readonly ApiKey? _apiKey;

    public ApiKeyMustExistRule(ApiKey? apiKey)
    {
        _apiKey = apiKey;
    }

    public string Message => "The account has no such api key";

    public bool IsBroken()
    {
        return _apiKey is null;
    }
}

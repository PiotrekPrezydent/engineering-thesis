namespace Dara.Modules.Groups.Application.AgentOwners;

// without this refusal the missing key would come out only at the first prompt, often to another member than the owner
public class ApiKeyRequiredException : Exception
{
    public ApiKeyRequiredException(string providerName) : base($"The model provider '{providerName}' needs an api key")
    {
    }
}

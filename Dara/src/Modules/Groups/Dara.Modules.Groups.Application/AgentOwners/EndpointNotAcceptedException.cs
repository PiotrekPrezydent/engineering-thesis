namespace Dara.Modules.Groups.Application.AgentOwners;

// a provider with an address of its own would leave out the saved one, and the prompts would go elsewhere than the account expects
public class EndpointNotAcceptedException : Exception
{
    public EndpointNotAcceptedException(string providerName, IEnumerable<string> accepting)
        : base($"The model provider '{providerName}' takes no endpoint, only: {string.Join(", ", accepting)}")
    {
    }
}

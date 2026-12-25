namespace Dara.Modules.Groups.Application.AgentOwners;

// a key or a configuration of a provider the server does not have would only fail at the first prompt
public class UnknownModelProviderException : Exception
{
    public UnknownModelProviderException(string providerName, IEnumerable<string> known)
        : base($"Unknown model provider '{providerName}', this server has: {string.Join(", ", known)}")
    {
    }
}

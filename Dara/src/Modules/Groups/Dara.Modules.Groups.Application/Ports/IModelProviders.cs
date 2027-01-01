namespace Dara.Modules.Groups.Application.Ports;

// the model providers this server can call; letter case and spaces around the name do not matter
public interface IModelProviders
{
    // throws UnknownModelProviderException
    void EnsureKnown(string providerName);

    // what an agent configuration may leave out or give; throws UnknownModelProviderException, EndpointNotAcceptedException
    // when the provider answers only at its own address and ApiKeyRequiredException when it does not work without a key
    void EnsureAccepts(string providerName, bool hasEndpoint, bool hasApiKey);
}

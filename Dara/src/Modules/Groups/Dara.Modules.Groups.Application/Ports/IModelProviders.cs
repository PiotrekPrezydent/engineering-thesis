namespace Dara.Modules.Groups.Application.Ports;

// the model providers this server can call; letter case and spaces around the name do not matter
public interface IModelProviders
{
    // throws UnknownModelProviderException
    void EnsureKnown(string providerName);

    // throws EndpointNotAcceptedException when the provider answers only at its own address
    void EnsureAcceptsEndpoint(string providerName);
}

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;

// the client of the request exists in identity, but plugins has not processed it yet; the api answers 409 client_not_ready
// and the client tries again after a while
public class ClientNotYetRegisteredException : Exception
{
    public ClientNotYetRegisteredException(Guid clientId) : base($"Client {clientId} is not registered yet")
    {
        ClientId = clientId;
    }

    public Guid ClientId { get; }
}

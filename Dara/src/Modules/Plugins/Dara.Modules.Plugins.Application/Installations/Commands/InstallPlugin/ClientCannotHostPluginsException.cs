namespace Dara.Modules.Plugins.Application.Installations.Commands.InstallPlugin;

// the client is not a plugin host or was revoked, the api turns it into 409
public class ClientCannotHostPluginsException : Exception
{
    public ClientCannotHostPluginsException(Guid clientId) : base($"Client {clientId} cannot have plugins")
    {
        ClientId = clientId;
    }

    public Guid ClientId { get; }
}

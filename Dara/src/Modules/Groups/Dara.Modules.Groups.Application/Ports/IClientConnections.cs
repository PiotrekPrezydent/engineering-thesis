namespace Dara.Modules.Groups.Application.Ports;

// the clients connected to the hub now; the host fills it, the module only reads it
public interface IClientConnections
{
    bool IsConnected(Guid clientId);
}

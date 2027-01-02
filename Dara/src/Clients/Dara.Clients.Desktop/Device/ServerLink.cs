namespace Dara.Clients.Desktop.Device;

// the connection to the server; the words are also the names of the styles of the panel (hub-status-...)
public enum ServerLink
{
    Connecting,
    Connected,
    // the client waits for its next try
    Reconnecting,
    Disconnected
}

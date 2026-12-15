namespace Dara.Clients.Sdk.Events.Connection;

public enum DaraConnectionState
{
    Connected,

    // the connection loop waits for its next try
    Reconnecting,

    Disconnected
}

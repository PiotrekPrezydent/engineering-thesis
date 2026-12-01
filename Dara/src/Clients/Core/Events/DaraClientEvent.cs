namespace Dara.Clients.Core.Events;

// everything the client wants its user to know, in one stream for a console or a UI (TASK-ENG-034-D12): notifications
// of the hub, the connection, the session, the plugins and the steps it runs; a UI switches on the type
public abstract record DaraClientEvent;

// a notification of the hub as it came: the method of IAppHubClient and its argument (a contract notification, a
// snapshot or a group id)
public sealed record HubNotificationReceived(string Method, object Payload) : DaraClientEvent;

public enum DaraConnectionState
{
    Connected,
    Reconnecting,
    Disconnected
}

public sealed record ConnectionChanged(DaraConnectionState State, string? Detail) : DaraClientEvent;

// the session is over (a refused refresh, a sign-out): the client needs a new code from the account panel
public sealed record SessionEnded(string Reason) : DaraClientEvent;

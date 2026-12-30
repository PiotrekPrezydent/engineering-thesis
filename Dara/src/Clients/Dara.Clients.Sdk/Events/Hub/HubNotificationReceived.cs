namespace Dara.Clients.Sdk.Events.Hub;

// a signal of the hub as it came: the method of IAppHubClient and its notification; never a snapshot, the data comes
// over http
public sealed record HubNotificationReceived(string Method, object Payload) : DaraClientEvent;

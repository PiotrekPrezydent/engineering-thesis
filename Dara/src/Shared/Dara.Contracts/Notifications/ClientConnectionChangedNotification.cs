namespace Dara.Contracts.Notifications;

// the client opened its first connection to the hub or lost the last one; IsConnected of the client says which
public record ClientConnectionChangedNotification(Guid ClientId);

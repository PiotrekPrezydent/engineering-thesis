namespace Dara.Contracts.Notifications;

// the server refuses the token of the client from now on and closes its connections right after this notification, so
// the client signs out
public record ClientRevokedNotification(Guid ClientId);

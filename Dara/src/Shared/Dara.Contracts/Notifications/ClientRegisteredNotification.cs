namespace Dara.Contracts.Notifications;

// Kind is one of ClientKinds
public record ClientRegisteredNotification(Guid ClientId, string Kind, string Name);

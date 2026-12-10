namespace Dara.Contracts.Notifications;

// the client reads its manifest, downloads the files it lacks and confirms them
public record ClientPluginsChangedNotification(Guid ClientId);

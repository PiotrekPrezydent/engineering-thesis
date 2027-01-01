namespace Dara.Contracts.Notifications;

// to every client of the account; the client itself reads its manifest, downloads the files it lacks and confirms them
public record ClientPluginsChangedNotification(Guid ClientId);

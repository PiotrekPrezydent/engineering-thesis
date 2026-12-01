namespace Dara.Shared.Contracts.Notifications;

// only a signal: the client reads its plugins over http, downloads the files it lacks and confirms them
public record ClientPluginsChangedNotification(Guid ClientId);

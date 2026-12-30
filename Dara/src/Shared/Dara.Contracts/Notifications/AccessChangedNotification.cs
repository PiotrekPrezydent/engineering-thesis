namespace Dara.Contracts.Notifications;

// a relation to the resource was granted to the receiver or revoked, so its lists may have changed
public record AccessChangedNotification(string ResourceType, Guid ResourceId);

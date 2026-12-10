namespace Dara.Contracts.Notifications;

// the group chose another agent configuration or lost the one it had
public record GroupAgentChangedNotification(Guid GroupId);

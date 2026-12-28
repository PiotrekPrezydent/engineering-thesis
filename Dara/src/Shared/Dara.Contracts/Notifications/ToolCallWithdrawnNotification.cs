namespace Dara.Contracts.Notifications;

// the server ended the call (its run was cancelled, no answer came in time) and takes no answer any more; the client stops
// the method when it still runs
public record ToolCallWithdrawnNotification(Guid ToolCallId);

namespace Dara.Contracts.Notifications;

// the plan was approved (Executing) or rejected (Rejected), see AgentRunStatuses; Version grows with every change of the
// run, so a client skips a signal older than the one it has
public record AgentRunStatusChangedNotification(Guid AgentRunId, string Status, long Version);

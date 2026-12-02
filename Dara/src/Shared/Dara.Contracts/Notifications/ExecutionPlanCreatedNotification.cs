using Dara.Contracts.StateSnapshots;

namespace Dara.Contracts.Notifications;

// the plan waits for the decision of its author
public record ExecutionPlanCreatedNotification(Guid AgentRunId, Guid GroupId, IReadOnlyList<PlanStepSnapshot> Steps);

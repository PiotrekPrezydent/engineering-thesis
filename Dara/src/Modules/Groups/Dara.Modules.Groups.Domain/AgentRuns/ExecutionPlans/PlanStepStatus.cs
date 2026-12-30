namespace Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;

public enum PlanStepStatus
{
    // waits for the steps before it
    Pending,
    // its tool call exists and waits for the executor
    Requested,
    Completed,
    // the call was rejected, failed or had no result in time, or a value filled from results did not fit and there was no call
    Failed,
    // the plan was rejected, an earlier step failed or the run was cancelled
    Cancelled
}

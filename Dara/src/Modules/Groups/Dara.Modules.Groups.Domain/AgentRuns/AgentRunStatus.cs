namespace Dara.Modules.Groups.Domain.AgentRuns;

// planning, the decision of the author, then the steps of an approved plan one by one
public enum AgentRunStatus
{
    PlanGenerating,
    PlanGenerationFailed,
    AwaitingApproval,
    Rejected,

    // an approved plan runs at once, there is no state between the approval and the first step
    Executing,
    Completed,

    // the first failed step stopped the plan
    Failed,

    // the author or the server stopped the run, a step in progress ends with its tool call
    Cancelled
}

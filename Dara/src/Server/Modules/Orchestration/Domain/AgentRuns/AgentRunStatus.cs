using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns;

// planning, the decision of the author, then the steps of an approved plan one by one
public record AgentRunStatus(string Value) : IValueObject
{
    public static AgentRunStatus PlanGenerating => new(nameof(PlanGenerating));
    public static AgentRunStatus PlanGenerationFailed => new(nameof(PlanGenerationFailed));
    public static AgentRunStatus AwaitingApproval => new(nameof(AwaitingApproval));
    public static AgentRunStatus Rejected => new(nameof(Rejected));

    // an approved plan runs at once, there is no state between the approval and the first step
    public static AgentRunStatus Executing => new(nameof(Executing));
    public static AgentRunStatus Completed => new(nameof(Completed));

    // the first failed step stopped the plan
    public static AgentRunStatus Failed => new(nameof(Failed));

    // the author stopped the plan, a step already sent may still record its result
    public static AgentRunStatus Cancelled => new(nameof(Cancelled));
}

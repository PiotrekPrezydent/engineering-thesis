using Dara.Server.BuildingBlocks.Integration;

namespace Dara.Server.Modules.Orchestration.Integration;

// a step of the plan changed its state, for the author: Sent, Running, Completed, Failed, TimedOut or Cancelled
public record PlanStepStatusChangedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid AuthorId { get; init; }
    public Guid StepId { get; init; }
    public int Number { get; init; }
    public string Status { get; init; }

    public PlanStepStatusChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid authorId,
        Guid stepId, int number, string status) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        AuthorId = authorId;
        StepId = stepId;
        Number = number;
        Status = status;
    }
}

using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// a step of the plan changed its state, for the author: Requested, Completed, Failed or Cancelled
public record PlanStepStatusChangedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid AuthorId { get; init; }
    public Guid ToolCallId { get; init; }
    public int Number { get; init; }
    public string Status { get; init; }

    public PlanStepStatusChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid authorId,
        Guid toolCallId, int number, string status) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        AuthorId = authorId;
        ToolCallId = toolCallId;
        Number = number;
        Status = status;
    }
}

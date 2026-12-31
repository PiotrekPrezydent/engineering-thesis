using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// a step of the plan changed its state (Requested, Completed, Failed or Cancelled), for the author and the participants
public record PlanStepStatusChangedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }
    public Guid ToolCallId { get; init; }
    public int Number { get; init; }
    public string Status { get; init; }

    public PlanStepStatusChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid authorId,
        IReadOnlyList<Guid> participantIds, Guid toolCallId, int number, string status) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
        ToolCallId = toolCallId;
        Number = number;
        Status = status;
    }
}

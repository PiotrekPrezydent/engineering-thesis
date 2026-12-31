using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// the plan waits for the decision of its author, the participants follow it; only a signal, a client reads the plan over http
public record ExecutionPlanCreatedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }

    public ExecutionPlanCreatedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid authorId,
        IReadOnlyList<Guid> participantIds) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
    }
}

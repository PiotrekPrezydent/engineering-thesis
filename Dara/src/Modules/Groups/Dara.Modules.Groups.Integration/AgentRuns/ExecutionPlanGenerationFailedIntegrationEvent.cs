using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// the reason is for the author, never with a key; the participants learn only that there is no plan
public record ExecutionPlanGenerationFailedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }
    public string Reason { get; init; }

    public ExecutionPlanGenerationFailedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid authorId,
        IReadOnlyList<Guid> participantIds, string reason) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
        Reason = reason;
    }
}

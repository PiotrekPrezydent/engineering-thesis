using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// the author approved the plan (Executing) or rejected it (Rejected); the author and the participants are told
public record AgentRunStatusChangedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }
    public string Status { get; init; }

    public AgentRunStatusChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid authorId,
        IReadOnlyList<Guid> participantIds, string status) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
        Status = status;
    }
}

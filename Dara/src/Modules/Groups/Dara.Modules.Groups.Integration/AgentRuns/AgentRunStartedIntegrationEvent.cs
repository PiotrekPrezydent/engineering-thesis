using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// the prompt started a run; the author and the participants are told
public record AgentRunStartedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid MessageId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }

    public AgentRunStartedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid messageId, Guid authorId,
        IReadOnlyList<Guid> participantIds) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        MessageId = messageId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
    }
}

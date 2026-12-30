using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.AgentRuns;

// the run ended: Completed, Failed (with the reason) or Cancelled; the author and the participants are told
public record AgentRunEndedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid AuthorId { get; init; }
    public IReadOnlyList<Guid> ParticipantIds { get; init; }
    public string Status { get; init; }
    public string? FailureReason { get; init; }

    public AgentRunEndedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid authorId,
        IReadOnlyList<Guid> participantIds, string status, string? failureReason) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        AuthorId = authorId;
        ParticipantIds = participantIds;
        Status = status;
        FailureReason = failureReason;
    }
}

using Dara.Server.BuildingBlocks.Integration;

namespace Dara.Server.Modules.Orchestration.Integration;

// the approved plan ended: Completed, Failed (with the reason of the first failed step) or Cancelled by the author
public record AgentRunEndedIntegrationEvent : IntegrationEventBase
{
    public Guid AgentRunId { get; init; }
    public Guid GroupId { get; init; }
    public Guid AuthorId { get; init; }
    public string Status { get; init; }
    public string? FailureReason { get; init; }

    public AgentRunEndedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid agentRunId, Guid groupId, Guid authorId, string status,
        string? failureReason) : base(eventId, occurredOn)
    {
        AgentRunId = agentRunId;
        GroupId = groupId;
        AuthorId = authorId;
        Status = status;
        FailureReason = failureReason;
    }
}

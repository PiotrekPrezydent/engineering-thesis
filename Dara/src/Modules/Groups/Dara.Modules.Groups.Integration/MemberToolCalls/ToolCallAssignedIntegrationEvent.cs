using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.MemberToolCalls;

// a call waits in the inbox of the executor, its client reads the inbox over http
public record ToolCallAssignedIntegrationEvent : IntegrationEventBase
{
    public Guid MemberId { get; init; }
    public Guid ToolCallId { get; init; }
    public Guid? AgentRunId { get; init; }

    public ToolCallAssignedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid memberId, Guid toolCallId, Guid? agentRunId)
        : base(eventId, occurredOn)
    {
        MemberId = memberId;
        ToolCallId = toolCallId;
        AgentRunId = agentRunId;
    }
}

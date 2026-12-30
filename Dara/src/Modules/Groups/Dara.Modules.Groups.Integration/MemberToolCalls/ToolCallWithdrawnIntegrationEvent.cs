using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.MemberToolCalls;

// the server ended a call its executor may still run, the client of the executor stops it
public record ToolCallWithdrawnIntegrationEvent : IntegrationEventBase
{
    public Guid MemberId { get; init; }
    public Guid ToolCallId { get; init; }

    public ToolCallWithdrawnIntegrationEvent(Guid eventId, DateTime occurredOn, Guid memberId, Guid toolCallId) : base(eventId, occurredOn)
    {
        MemberId = memberId;
        ToolCallId = toolCallId;
    }
}

using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// another configuration or none, the members read it over http
public record GroupAgentChangedIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public GroupAgentChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberIds = memberIds;
    }
}

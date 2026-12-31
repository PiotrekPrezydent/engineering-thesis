using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// another name or owner, the members read it over http
public record GroupDetailsChangedIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public GroupDetailsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberIds = memberIds;
    }
}

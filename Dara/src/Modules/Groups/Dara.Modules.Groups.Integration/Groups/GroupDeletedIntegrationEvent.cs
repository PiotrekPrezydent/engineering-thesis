using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// member ids are the last members of the group
public record GroupDeletedIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public GroupDeletedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberIds = memberIds;
    }
}

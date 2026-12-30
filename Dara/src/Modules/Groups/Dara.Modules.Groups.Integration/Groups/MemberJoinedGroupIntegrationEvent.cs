using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// member ids already have the new member
public record MemberJoinedGroupIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public Guid MemberId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public MemberJoinedGroupIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, Guid memberId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberId = memberId;
        MemberIds = memberIds;
    }
}

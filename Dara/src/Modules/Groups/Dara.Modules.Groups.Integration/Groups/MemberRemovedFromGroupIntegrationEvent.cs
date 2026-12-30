using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// the owner removed the member; member ids are the ones who stayed, the removed one is told too
public record MemberRemovedFromGroupIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public Guid MemberId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public MemberRemovedFromGroupIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, Guid memberId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberId = memberId;
        MemberIds = memberIds;
    }
}

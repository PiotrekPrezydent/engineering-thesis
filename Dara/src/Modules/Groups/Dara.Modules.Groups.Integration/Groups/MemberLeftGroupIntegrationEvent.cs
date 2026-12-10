using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Groups.Integration.Groups;

// member ids are the ones who stayed, the one who left is told too
public record MemberLeftGroupIntegrationEvent : IntegrationEventBase
{
    public Guid GroupId { get; init; }
    public Guid MemberId { get; init; }
    public IReadOnlyList<Guid> MemberIds { get; init; }

    public MemberLeftGroupIntegrationEvent(Guid eventId, DateTime occurredOn, Guid groupId, Guid memberId, IReadOnlyList<Guid> memberIds) : base(eventId, occurredOn)
    {
        GroupId = groupId;
        MemberId = memberId;
        MemberIds = memberIds;
    }
}

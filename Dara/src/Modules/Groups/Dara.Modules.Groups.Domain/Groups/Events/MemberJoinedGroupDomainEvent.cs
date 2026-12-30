using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// member ids already have the new member
public record MemberJoinedGroupDomainEvent(GroupId GroupId, MemberId MemberId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

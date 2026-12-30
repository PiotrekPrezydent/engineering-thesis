using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// the owner removed the member, member ids are the ones who stayed
public record MemberRemovedFromGroupDomainEvent(GroupId GroupId, MemberId MemberId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

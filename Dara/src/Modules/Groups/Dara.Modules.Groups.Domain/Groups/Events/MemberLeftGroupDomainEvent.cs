using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// member ids are the ones who stayed
public record MemberLeftGroupDomainEvent(GroupId GroupId, MemberId MemberId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

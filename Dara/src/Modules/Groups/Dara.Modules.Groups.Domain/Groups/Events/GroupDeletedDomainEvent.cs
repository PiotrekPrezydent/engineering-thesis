using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// member ids are the last members, runs of the group in progress are stopped
public record GroupDeletedDomainEvent(GroupId GroupId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

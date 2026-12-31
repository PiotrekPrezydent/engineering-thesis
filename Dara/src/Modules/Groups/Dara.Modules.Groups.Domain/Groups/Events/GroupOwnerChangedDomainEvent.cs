using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

public record GroupOwnerChangedDomainEvent(GroupId GroupId, MemberId PreviousOwnerId, MemberId OwnerId,
    IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

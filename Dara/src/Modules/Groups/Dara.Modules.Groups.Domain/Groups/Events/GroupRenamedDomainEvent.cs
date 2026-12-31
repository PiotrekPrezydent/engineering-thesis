using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

public record GroupRenamedDomainEvent(GroupId GroupId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

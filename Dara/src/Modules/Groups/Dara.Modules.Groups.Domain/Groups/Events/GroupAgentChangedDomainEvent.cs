using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// another configuration or none, without its values
public record GroupAgentChangedDomainEvent(GroupId GroupId, IReadOnlyList<MemberId> MemberIds) : DomainEventBase;

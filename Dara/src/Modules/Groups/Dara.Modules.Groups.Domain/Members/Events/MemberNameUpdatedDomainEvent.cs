using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Groups.Domain.Members.Events;

public record MemberNameUpdatedDomainEvent(MemberId Id, string NewName) : DomainEventBase;
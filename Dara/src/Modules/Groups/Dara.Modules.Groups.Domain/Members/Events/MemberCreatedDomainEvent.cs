using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Groups.Domain.Members.Events;

public record MemberCreatedDomainEvent(MemberId MemberId) : DomainEventBase;
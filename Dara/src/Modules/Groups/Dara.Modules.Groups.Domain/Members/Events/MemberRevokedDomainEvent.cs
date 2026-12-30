using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Groups.Domain.Members.Events;

// the successor is the member of the same account that takes over the groups of the revoked one
public record MemberRevokedDomainEvent(MemberId MemberId, MemberId SuccessorId) : DomainEventBase;

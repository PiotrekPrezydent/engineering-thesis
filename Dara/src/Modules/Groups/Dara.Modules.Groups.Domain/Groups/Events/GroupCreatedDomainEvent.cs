using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

// the owner is the first member
public record GroupCreatedDomainEvent(GroupId GroupId, MemberId OwnerId, string Name) : DomainEventBase;

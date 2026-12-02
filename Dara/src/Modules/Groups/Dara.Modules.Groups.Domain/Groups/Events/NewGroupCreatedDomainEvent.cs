using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Events;

public record NewGroupCreatedDomainEvent(GroupId GroupId, MemberId CreatorId, string Name) : DomainEventBase;
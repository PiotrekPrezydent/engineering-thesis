using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Events;

namespace Dara.Modules.Authorization.Application.RelationTuples.Events.RelationsChanged;

public record RelationRevokedNotification : DomainEventNotificationBase<RelationRevokedDomainEvent>
{
    public RelationRevokedNotification(Guid notificationId, RelationRevokedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

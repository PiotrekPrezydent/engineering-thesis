using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Events;

namespace Dara.Modules.Authorization.Application.RelationTuples.Events.RelationsChanged;

public record RelationGrantedNotification : DomainEventNotificationBase<RelationGrantedDomainEvent>
{
    public RelationGrantedNotification(Guid notificationId, RelationGrantedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;

namespace Dara.Modules.Plugins.Application.Cascades.RemoveCollectionFromClient;

public record CollectionUnsubscribedNotification : DomainEventNotificationBase<CollectionUnsubscribedDomainEvent>
{
    public CollectionUnsubscribedNotification(Guid notificationId, CollectionUnsubscribedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

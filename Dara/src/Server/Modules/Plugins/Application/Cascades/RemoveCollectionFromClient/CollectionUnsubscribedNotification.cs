using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers.Events;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RemoveCollectionFromClient;

public record CollectionUnsubscribedNotification : DomainEventNotificationBase<CollectionUnsubscribedDomainEvent>
{
    public CollectionUnsubscribedNotification(Guid notificationId, CollectionUnsubscribedDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

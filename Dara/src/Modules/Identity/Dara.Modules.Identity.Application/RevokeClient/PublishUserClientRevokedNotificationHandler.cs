using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Identity.Application.RevokeClient;

public class PublishUserClientRevokedNotificationHandler : IDomainEventNotificationHandler<UserClientRevokedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishUserClientRevokedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(UserClientRevokedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new UserClientRevokedIntegrationEvent(notification.NotificationId, domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value));
    }
}

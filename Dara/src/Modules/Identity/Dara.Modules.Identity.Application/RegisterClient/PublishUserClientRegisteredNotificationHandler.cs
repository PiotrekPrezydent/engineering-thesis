using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Identity.Application.RegisterClient;

public class PublishUserClientRegisteredNotificationHandler : IDomainEventNotificationHandler<UserClientRegisteredNotification>
{
    private readonly IEventBus _eventBus;

    public PublishUserClientRegisteredNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(UserClientRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new UserClientRegisteredIntegrationEvent(notification.NotificationId, domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Name, domainEvent.Type.ToString()));
    }
}

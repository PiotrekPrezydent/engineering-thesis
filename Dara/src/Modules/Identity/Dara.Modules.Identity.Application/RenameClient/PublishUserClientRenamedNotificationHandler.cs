using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Identity.Application.RenameClient;

public class PublishUserClientRenamedNotificationHandler : IDomainEventNotificationHandler<UserClientRenamedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishUserClientRenamedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(UserClientRenamedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new UserClientRenamedIntegrationEvent(notification.NotificationId, domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Name));
    }
}

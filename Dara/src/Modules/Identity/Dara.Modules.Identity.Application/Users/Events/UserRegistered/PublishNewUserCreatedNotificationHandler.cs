using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration.Users;

namespace Dara.Modules.Identity.Application.Users.Events.UserRegistered;

public class PublishNewUserCreatedNotificationHandler : IDomainEventNotificationHandler<UserRegisteredNotification>
{
    private readonly IEventBus _eventBus;

    public PublishNewUserCreatedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(UserRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new NewUserCreatedIntegrationEvent(notification.EventIdOf<NewUserCreatedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.UserId.Value, domainEvent.MainClientId.Value));
    }
}

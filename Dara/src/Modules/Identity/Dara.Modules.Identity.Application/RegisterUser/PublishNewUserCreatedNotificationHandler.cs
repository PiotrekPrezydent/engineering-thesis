using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration;

namespace Dara.Modules.Identity.Application.RegisterUser;

// the new account is published with its panel client, created together; its relations leave through the policy of
// IdentityCompositionRoot
public class PublishNewUserCreatedNotificationHandler : IDomainEventNotificationHandler<PanelClientCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishNewUserCreatedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PanelClientCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new NewUserCreatedIntegrationEvent(notification.NotificationId, domainEvent.OccurredOn,
            domainEvent.UserId.Value, domainEvent.ClientId.Value));
    }
}

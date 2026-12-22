using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRegistered;

public class PublishClientRegisteredNotificationHandler : IDomainEventNotificationHandler<ClientRegisteredNotification>
{
    private readonly IEventBus _eventBus;

    public PublishClientRegisteredNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ClientRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ClientRegisteredIntegrationEvent(notification.EventIdOf<ClientRegisteredIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Kind.ToString(), domainEvent.Name, domainEvent.IsMain));
    }
}

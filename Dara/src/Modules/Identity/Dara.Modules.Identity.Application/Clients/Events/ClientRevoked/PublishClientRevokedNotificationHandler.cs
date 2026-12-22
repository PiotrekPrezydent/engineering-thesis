using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRevoked;

public class PublishClientRevokedNotificationHandler : IDomainEventNotificationHandler<ClientRevokedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishClientRevokedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ClientRevokedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ClientRevokedIntegrationEvent(notification.EventIdOf<ClientRevokedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Kind.ToString()));
    }
}

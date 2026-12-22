using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRenamed;

public class PublishClientRenamedNotificationHandler : IDomainEventNotificationHandler<ClientRenamedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishClientRenamedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ClientRenamedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ClientRenamedIntegrationEvent(notification.EventIdOf<ClientRenamedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Name));
    }
}

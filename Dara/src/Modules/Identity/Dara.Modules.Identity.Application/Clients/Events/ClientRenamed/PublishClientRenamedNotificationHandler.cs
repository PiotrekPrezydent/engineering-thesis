using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Identity.Integration.Clients;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRenamed;

internal class PublishClientRenamedNotificationHandler : IDomainEventNotificationHandler<ClientRenamedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishClientRenamedNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(ClientRenamedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ClientRenamedIntegrationEvent(notification.EventIdOf<ClientRenamedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, _messageContext.Sequence, domainEvent.Name));
    }
}

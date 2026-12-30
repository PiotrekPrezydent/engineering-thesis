using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRevoked;

internal class PublishClientRevokedRelationsNotificationHandler : IDomainEventNotificationHandler<ClientRevokedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishClientRevokedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(ClientRevokedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.RemoveObject(IdentityAuth.Client, domainEvent.ClientId.Value)
            ]));
    }
}

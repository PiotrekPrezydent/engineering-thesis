using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;
using static Dara.Modules.Identity.Application.AccessControl.IdentityAuth.Relations;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRegistered;

internal class PublishClientRegisteredRelationsNotificationHandler : IDomainEventNotificationHandler<ClientRegisteredNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishClientRegisteredRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(ClientRegisteredNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var userId = domainEvent.UserId.Value;
        var clientId = domainEvent.ClientId.Value;

        // the main client manages the account, every other client is managed by it
        RelationChange[] changes = domainEvent.IsMain
            ? [RelationChanges.Add(IdentityAuth.User, userId, MainPanel, IdentityAuth.Client, clientId)]
            : [
                RelationChanges.Add(IdentityAuth.User, userId, AuthorizedClient, IdentityAuth.Client, clientId),
                RelationChanges.Add(IdentityAuth.Client, clientId, ControlledBy, IdentityAuth.User, userId)
            ];

        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence, changes));
    }
}

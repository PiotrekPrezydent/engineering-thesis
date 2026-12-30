using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;

// every relation of the group goes, agent_run#parent of its runs too, so only authors and participants read them
internal class PublishGroupDeletedRelationsNotificationHandler : IDomainEventNotificationHandler<GroupDeletedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishGroupDeletedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(GroupDeletedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.RemoveObject(GroupsAuth.Group, domainEvent.GroupId.Value)
            ]));
    }
}

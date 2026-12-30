using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupOwnerChanged;

// a group has one owner; the relation of the membership comes from the join
internal class PublishGroupOwnerChangedRelationsNotificationHandler : IDomainEventNotificationHandler<GroupOwnerChangedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishGroupOwnerChangedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(GroupOwnerChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.Remove(GroupsAuth.Group, domainEvent.GroupId.Value, Owner, GroupsAuth.Member, domainEvent.PreviousOwnerId.Value),
                RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Owner, GroupsAuth.Member, domainEvent.OwnerId.Value)
            ]));
    }
}

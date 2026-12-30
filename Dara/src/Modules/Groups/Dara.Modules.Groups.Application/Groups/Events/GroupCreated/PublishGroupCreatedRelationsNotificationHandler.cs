using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupCreated;

// the owner is the first member
internal class PublishGroupCreatedRelationsNotificationHandler : IDomainEventNotificationHandler<GroupCreatedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishGroupCreatedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(GroupCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Owner, GroupsAuth.Member, domainEvent.OwnerId.Value),
                RelationChanges.Add(GroupsAuth.Group, domainEvent.GroupId.Value, Member, GroupsAuth.Member, domainEvent.OwnerId.Value)
            ]));
    }
}

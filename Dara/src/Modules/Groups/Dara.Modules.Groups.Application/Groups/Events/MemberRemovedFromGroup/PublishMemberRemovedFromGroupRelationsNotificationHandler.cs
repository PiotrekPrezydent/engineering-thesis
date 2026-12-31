using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;

// the member still reads the runs it started; those it only took part in need the membership
internal class PublishMemberRemovedFromGroupRelationsNotificationHandler : IDomainEventNotificationHandler<MemberRemovedFromGroupNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishMemberRemovedFromGroupRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(MemberRemovedFromGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence,
            [
                RelationChanges.Remove(GroupsAuth.Group, domainEvent.GroupId.Value, Member, GroupsAuth.Member, domainEvent.MemberId.Value)
            ]));
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;

// the members who stayed and the removed one are told
public class PublishMemberRemovedFromGroupNotificationHandler : IDomainEventNotificationHandler<MemberRemovedFromGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberRemovedFromGroupNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberRemovedFromGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new MemberRemovedFromGroupIntegrationEvent(notification.EventIdOf<MemberRemovedFromGroupIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

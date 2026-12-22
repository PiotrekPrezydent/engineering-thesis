using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberLeftGroup;

// the members who stayed and the one who left are told
public class PublishMemberLeftGroupNotificationHandler : IDomainEventNotificationHandler<MemberLeftGroupNotification>
{
    private readonly IEventBus _eventBus;

    public PublishMemberLeftGroupNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberLeftGroupNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new MemberLeftGroupIntegrationEvent(notification.EventIdOf<MemberLeftGroupIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

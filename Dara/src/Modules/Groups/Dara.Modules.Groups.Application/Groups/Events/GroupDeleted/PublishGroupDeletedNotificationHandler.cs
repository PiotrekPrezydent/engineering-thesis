using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;

// the last members are told
public class PublishGroupDeletedNotificationHandler : IDomainEventNotificationHandler<GroupDeletedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupDeletedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupDeletedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new GroupDeletedIntegrationEvent(notification.EventIdOf<GroupDeletedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

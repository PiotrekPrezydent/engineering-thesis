using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupCreated;

// the host tells the client of the owner
public class PublishGroupCreatedNotificationHandler : IDomainEventNotificationHandler<GroupCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupCreatedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new GroupCreatedIntegrationEvent(notification.EventIdOf<GroupCreatedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.OwnerId.Value, domainEvent.Name));
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration;

namespace Dara.Modules.Groups.Application.Groups.CreateNewGroup;

public class PublishNewGroupCreatedNotificationHandler : IDomainEventNotificationHandler<NewGroupCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishNewGroupCreatedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(NewGroupCreatedNotification notification)
    {
        await _eventBus.PublishAsync(new NewGroupCreatedIntegrationEvent(notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.GroupId,
            notification.DomainEvent.CreatorId,
            notification.DomainEvent.Name));
    }
}
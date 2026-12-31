using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupOwnerChanged;

// the members read the new owner over http
internal class PublishGroupOwnerChangedNotificationHandler : IDomainEventNotificationHandler<GroupOwnerChangedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupOwnerChangedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupOwnerChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new GroupDetailsChangedIntegrationEvent(notification.EventIdOf<GroupDetailsChangedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupRenamed;

// the members read the new name over http
internal class PublishGroupRenamedNotificationHandler : IDomainEventNotificationHandler<GroupRenamedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupRenamedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupRenamedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new GroupDetailsChangedIntegrationEvent(notification.EventIdOf<GroupDetailsChangedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

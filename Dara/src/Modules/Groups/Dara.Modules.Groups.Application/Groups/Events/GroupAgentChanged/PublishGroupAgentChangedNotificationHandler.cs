using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.Groups;

namespace Dara.Modules.Groups.Application.Groups.Events.GroupAgentChanged;

// the members read the new agent over http
public class PublishGroupAgentChangedNotificationHandler : IDomainEventNotificationHandler<GroupAgentChangedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishGroupAgentChangedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(GroupAgentChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new GroupAgentChangedIntegrationEvent(notification.EventIdOf<GroupAgentChangedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.GroupId.Value, domainEvent.MemberIds.Select(id => id.Value).ToList()));
    }
}

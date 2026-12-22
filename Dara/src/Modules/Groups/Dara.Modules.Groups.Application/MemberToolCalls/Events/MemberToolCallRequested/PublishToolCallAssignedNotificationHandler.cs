using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallRequested;

// the call is saved, the hub tells its executor to read the inbox
public class PublishToolCallAssignedNotificationHandler : IDomainEventNotificationHandler<MemberToolCallRequestedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishToolCallAssignedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberToolCallRequestedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ToolCallAssignedIntegrationEvent(notification.EventIdOf<ToolCallAssignedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.MemberId.Value, domainEvent.ToolCallId.Value, domainEvent.AgentRunId?.Value));
    }
}

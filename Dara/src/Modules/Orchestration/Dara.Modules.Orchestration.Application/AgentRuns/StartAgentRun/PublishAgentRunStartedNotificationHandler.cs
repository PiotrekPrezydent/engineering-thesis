using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Orchestration.Integration;

namespace Dara.Modules.Orchestration.Application.AgentRuns.StartAgentRun;

public class PublishAgentRunStartedNotificationHandler : IDomainEventNotificationHandler<AgentRunStartedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAgentRunStartedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(AgentRunStartedNotification notification)
    {
        await _eventBus.PublishAsync(new AgentRunStartedIntegrationEvent(
            notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.GroupId.Value,
            notification.DomainEvent.AuthorId.Value,
            notification.DomainEvent.MessageId));
    }
}

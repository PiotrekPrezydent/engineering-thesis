using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Orchestration.Integration;

namespace Dara.Modules.Orchestration.Application.AgentRuns.RejectExecutionPlan;

public class PublishAgentRunRejectedNotificationHandler : IDomainEventNotificationHandler<AgentRunRejectedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAgentRunRejectedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(AgentRunRejectedNotification notification)
    {
        await _eventBus.PublishAsync(new AgentRunRejectedIntegrationEvent(
            notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.GroupId.Value,
            notification.DomainEvent.AuthorId.Value));
    }
}

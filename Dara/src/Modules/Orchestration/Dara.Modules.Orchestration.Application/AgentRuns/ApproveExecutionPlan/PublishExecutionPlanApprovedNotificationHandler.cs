using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Orchestration.Integration;

namespace Dara.Modules.Orchestration.Application.AgentRuns.ApproveExecutionPlan;

public class PublishExecutionPlanApprovedNotificationHandler : IDomainEventNotificationHandler<ExecutionPlanApprovedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishExecutionPlanApprovedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ExecutionPlanApprovedNotification notification)
    {
        await _eventBus.PublishAsync(new ExecutionPlanApprovedIntegrationEvent(
            notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.GroupId.Value,
            notification.DomainEvent.AuthorId.Value));
    }
}

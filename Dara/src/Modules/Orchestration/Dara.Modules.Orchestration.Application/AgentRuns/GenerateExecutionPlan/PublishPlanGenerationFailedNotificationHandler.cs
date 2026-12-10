using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Orchestration.Integration;

namespace Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;

public class PublishPlanGenerationFailedNotificationHandler : IDomainEventNotificationHandler<PlanGenerationFailedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPlanGenerationFailedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PlanGenerationFailedNotification notification)
    {
        await _eventBus.PublishAsync(new ExecutionPlanGenerationFailedIntegrationEvent(
            notification.NotificationId,
            notification.DomainEvent.OccurredOn,
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.GroupId.Value,
            notification.DomainEvent.AuthorId.Value,
            notification.DomainEvent.Reason));
    }
}

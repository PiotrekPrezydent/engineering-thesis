using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationFailed;

// the reason is for the author, never with a key
public class PublishPlanGenerationFailedNotificationHandler : IDomainEventNotificationHandler<PlanGenerationFailedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPlanGenerationFailedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PlanGenerationFailedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ExecutionPlanGenerationFailedIntegrationEvent(notification.EventIdOf<ExecutionPlanGenerationFailedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.AgentRunId.Value, domainEvent.GroupId.Value, domainEvent.AuthorId.Value, domainEvent.Reason));
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationFailed;

// the reason is for the author, never with a key
internal class PublishPlanGenerationFailedNotificationHandler : IDomainEventNotificationHandler<PlanGenerationFailedNotification>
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
            domainEvent.AgentRunId.Value, domainEvent.AuthorId.Value, domainEvent.ParticipantIds.Select(id => id.Value).ToList(), domainEvent.Reason));
    }
}

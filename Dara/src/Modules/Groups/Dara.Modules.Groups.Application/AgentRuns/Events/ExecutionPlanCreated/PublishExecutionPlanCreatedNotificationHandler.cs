using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.ExecutionPlanCreated;

// only a signal, the client reads the plan over http
internal class PublishExecutionPlanCreatedNotificationHandler : IDomainEventNotificationHandler<ExecutionPlanCreatedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishExecutionPlanCreatedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(ExecutionPlanCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new ExecutionPlanCreatedIntegrationEvent(notification.EventIdOf<ExecutionPlanCreatedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.AgentRunId.Value, domainEvent.AuthorId.Value, domainEvent.ParticipantIds.Select(id => id.Value).ToList()));
    }
}

using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanStepChanged;

// the author and the participants follow the plan step by step
internal class PublishPlanStepChangedNotificationHandler : IDomainEventNotificationHandler<PlanStepChangedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishPlanStepChangedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(PlanStepChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new PlanStepStatusChangedIntegrationEvent(notification.EventIdOf<PlanStepStatusChangedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.AgentRunId.Value, domainEvent.AuthorId.Value, domainEvent.ParticipantIds.Select(id => id.Value).ToList(),
            domainEvent.ToolCallId.Value, domainEvent.Number, domainEvent.Status.ToString()));
    }
}

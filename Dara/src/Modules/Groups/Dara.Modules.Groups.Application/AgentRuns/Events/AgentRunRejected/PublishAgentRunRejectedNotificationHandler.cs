using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunRejected;

// nothing of the plan ran; the author and the participants are told
public class PublishAgentRunRejectedNotificationHandler : IDomainEventNotificationHandler<AgentRunRejectedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAgentRunRejectedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(AgentRunRejectedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new AgentRunStatusChangedIntegrationEvent(notification.EventIdOf<AgentRunStatusChangedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.AgentRunId.Value, domainEvent.GroupId.Value, domainEvent.AuthorId.Value,
            domainEvent.ParticipantIds.Select(id => id.Value).ToList(), AgentRunStatus.Rejected.Value));
    }
}

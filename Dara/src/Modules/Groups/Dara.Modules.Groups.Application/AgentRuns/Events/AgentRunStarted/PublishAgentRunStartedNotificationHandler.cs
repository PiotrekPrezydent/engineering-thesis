using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunStarted;

// the author and the participants are told
public class PublishAgentRunStartedNotificationHandler : IDomainEventNotificationHandler<AgentRunStartedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAgentRunStartedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(AgentRunStartedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _eventBus.PublishAsync(new AgentRunStartedIntegrationEvent(notification.EventIdOf<AgentRunStartedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.AgentRunId.Value, domainEvent.GroupId.Value, domainEvent.MessageId.Value, domainEvent.AuthorId.Value,
            domainEvent.ParticipantIds.Select(id => id.Value).ToList()));
    }
}

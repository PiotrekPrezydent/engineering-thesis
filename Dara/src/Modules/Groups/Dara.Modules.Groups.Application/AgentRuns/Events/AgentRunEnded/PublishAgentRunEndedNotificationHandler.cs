using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Integration.AgentRuns;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

// the author and the participants learn how the run ended; a cancel by the server has its reason
public class PublishAgentRunEndedNotificationHandler :
    IDomainEventNotificationHandler<AgentRunCompletedNotification>,
    IDomainEventNotificationHandler<AgentRunFailedNotification>,
    IDomainEventNotificationHandler<AgentRunCancelledNotification>
{
    private readonly IEventBus _eventBus;

    public PublishAgentRunEndedNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(AgentRunCompletedNotification notification)
    {
        var e = notification.DomainEvent;
        await PublishAsync(notification.EventIdOf<AgentRunEndedIntegrationEvent>(), e.OccurredOn, e.AgentRunId, e.GroupId.Value, e.AuthorId, e.ParticipantIds,
            AgentRunStatus.Completed, failureReason: null);
    }

    public async Task HandleAsync(AgentRunFailedNotification notification)
    {
        var e = notification.DomainEvent;
        await PublishAsync(notification.EventIdOf<AgentRunEndedIntegrationEvent>(), e.OccurredOn, e.AgentRunId, e.GroupId.Value, e.AuthorId, e.ParticipantIds,
            AgentRunStatus.Failed, e.Reason);
    }

    public async Task HandleAsync(AgentRunCancelledNotification notification)
    {
        var e = notification.DomainEvent;
        await PublishAsync(notification.EventIdOf<AgentRunEndedIntegrationEvent>(), e.OccurredOn, e.AgentRunId, e.GroupId.Value, e.AuthorId, e.ParticipantIds,
            AgentRunStatus.Cancelled, e.Reason);
    }

    private async Task PublishAsync(Guid eventId, DateTime occurredOn, AgentRunId agentRunId, Guid groupId, MemberId authorId,
        IReadOnlyList<MemberId> participantIds, AgentRunStatus status, string? failureReason)
    {
        await _eventBus.PublishAsync(new AgentRunEndedIntegrationEvent(eventId, occurredOn, agentRunId.Value, groupId, authorId.Value,
            participantIds.Select(id => id.Value).ToList(), status.Value, failureReason));
    }
}

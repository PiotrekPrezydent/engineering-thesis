using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunStarted;

// the run belongs to its group, its author and the members whose tools it froze; one event with all of them, the
// inbox would drop a second one of this type
internal class PublishAgentRunStartedRelationsNotificationHandler : IDomainEventNotificationHandler<AgentRunStartedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishAgentRunStartedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(AgentRunStartedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var runId = domainEvent.AgentRunId.Value;

        List<RelationChange> changes =
        [
            RelationChanges.Add(GroupsAuth.AgentRun, runId, Parent, GroupsAuth.Group, domainEvent.GroupId.Value),
            RelationChanges.Add(GroupsAuth.AgentRun, runId, Author, GroupsAuth.Member, domainEvent.AuthorId.Value)
        ];
        foreach (var participantId in domainEvent.ParticipantIds)
            changes.Add(RelationChanges.Add(GroupsAuth.AgentRun, runId, Participant, GroupsAuth.Member, participantId.Value));

        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence, changes));
    }
}

using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Groups.Application.AccessControl;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallRequested;

// the executor reads its call, and whoever reads the run that asked for it
internal class PublishMemberToolCallRequestedRelationsNotificationHandler : IDomainEventNotificationHandler<MemberToolCallRequestedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishMemberToolCallRequestedRelationsNotificationHandler(IEventBus eventBus, IOutboxMessageContext messageContext)
    {
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(MemberToolCallRequestedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var toolCallId = domainEvent.ToolCallId.Value;

        List<RelationChange> changes =
        [
            RelationChanges.Add(GroupsAuth.MemberToolCall, toolCallId, Executor, GroupsAuth.Member, domainEvent.MemberId.Value),
            RelationChanges.Add(GroupsAuth.MemberToolCall, toolCallId, Parent, GroupsAuth.AgentRun, domainEvent.AgentRunId.Value)
        ];

        await _eventBus.PublishAsync(new RelationTuplesChangedIntegrationEvent(notification.EventIdOf<RelationTuplesChangedIntegrationEvent>(), domainEvent.OccurredOn,
            _messageContext.Sequence, changes));
    }
}

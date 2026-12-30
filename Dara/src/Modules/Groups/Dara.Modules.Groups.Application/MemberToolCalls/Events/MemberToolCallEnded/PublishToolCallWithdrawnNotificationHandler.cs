using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Integration.MemberToolCalls;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallEnded;

// a cancel and a timeout end the call without its executor, which may still run the method; any other end is its own answer
internal class PublishToolCallWithdrawnNotificationHandler : IDomainEventNotificationHandler<MemberToolCallEndedNotification>
{
    private readonly IEventBus _eventBus;

    public PublishToolCallWithdrawnNotificationHandler(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public async Task HandleAsync(MemberToolCallEndedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.Status is MemberToolCallStatus.Cancelled or MemberToolCallStatus.TimedOut)
            await _eventBus.PublishAsync(new ToolCallWithdrawnIntegrationEvent(notification.EventIdOf<ToolCallWithdrawnIntegrationEvent>(),
                domainEvent.OccurredOn, domainEvent.MemberId.Value, domainEvent.ToolCallId.Value));
    }
}

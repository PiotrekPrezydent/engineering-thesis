using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.CancelToolCall;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

// the call that waits for its executor is cancelled in its own transaction; a late result then gets a conflict
internal class CancelToolCallOfCancelledRunNotificationHandler : IDomainEventNotificationHandler<AgentRunCancelledNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public CancelToolCallOfCancelledRunNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(AgentRunCancelledNotification notification)
    {
        if (notification.DomainEvent.InProgressToolCallId is { } toolCallId)
            await _commandScheduler.EnqueueAsync(new CancelToolCallCommand(toolCallId.Value));
    }
}

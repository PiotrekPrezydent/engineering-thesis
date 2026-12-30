using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.RequestMemberToolCall;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanStepReady;

// runs after the save, so the tool call of the step is made by its own durable command
internal class RequestMemberToolCallNotificationHandler : IDomainEventNotificationHandler<PlanStepReadyNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public RequestMemberToolCallNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(PlanStepReadyNotification notification)
    {
        await _commandScheduler.EnqueueAsync(new RequestMemberToolCallCommand(notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.ToolCallId.Value));
    }
}

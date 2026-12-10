using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Commands.EndPlanStep;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Events.MemberToolCallEnded;

// the end of a call wakes its run in another transaction: the next step or the end; a call made by hand has no run
public class EndPlanStepNotificationHandler : IDomainEventNotificationHandler<MemberToolCallEndedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public EndPlanStepNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(MemberToolCallEndedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.AgentRunId is { } agentRunId)
            await _commandScheduler.EnqueueAsync(new EndPlanStepCommand(agentRunId.Value, domainEvent.ToolCallId.Value, domainEvent.Status,
                domainEvent.FailureReason));
    }
}

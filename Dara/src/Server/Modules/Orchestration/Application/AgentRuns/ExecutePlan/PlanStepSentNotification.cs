using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

public record PlanStepSentNotification : DomainEventNotificationBase<PlanStepSentDomainEvent>
{
    public PlanStepSentNotification(Guid notificationId, PlanStepSentDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

// waiting for the ack takes seconds, so it is a command of its own that runs beside the others and survives a restart
public class PlanStepSentNotificationHandler : IDomainEventNotificationHandler<PlanStepSentNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public PlanStepSentNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(PlanStepSentNotification notification)
    {
        var dispatch = notification.DomainEvent.Dispatch;

        await _commandScheduler.EnqueueAsync(new DeliverPlanStepCommand(new PlanStepDelivery(
            dispatch.AgentRunId.Value,
            dispatch.StepId.Value,
            dispatch.ClientId.Value,
            dispatch.ToolId.Value,
            dispatch.FunctionName,
            dispatch.Arguments.Select(a => new PlanStepArgument(a.Name, a.Json)).ToList())));
    }
}

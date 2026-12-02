using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;

namespace Dara.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

public record PlanStepReadyNotification : DomainEventNotificationBase<PlanStepReadyDomainEvent>
{
    public PlanStepReadyNotification(Guid notificationId, PlanStepReadyDomainEvent domainEvent) : base(notificationId, domainEvent)
    {
    }
}

// runs after the save, so the step is sent by its own durable command
public class PlanStepReadyNotificationHandler : IDomainEventNotificationHandler<PlanStepReadyNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public PlanStepReadyNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(PlanStepReadyNotification notification)
    {
        await _commandScheduler.EnqueueAsync(new SendPlanStepCommand(
            notification.DomainEvent.AgentRunId.Value,
            notification.DomainEvent.StepId.Value));
    }
}

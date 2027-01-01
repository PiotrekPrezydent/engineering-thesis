using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationFailed;
using Dara.Modules.Groups.Application.AgentRuns.Planning;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;

// a model still working on the plan of a run that was stopped or ran out of time would keep a place that another run waits for
internal class InterruptPlanGenerationNotificationHandler :
    IDomainEventNotificationHandler<AgentRunCancelledNotification>,
    IDomainEventNotificationHandler<PlanGenerationFailedNotification>
{
    private readonly RunningPlanGenerations _generations;

    public InterruptPlanGenerationNotificationHandler(RunningPlanGenerations generations)
    {
        _generations = generations;
    }

    public Task HandleAsync(AgentRunCancelledNotification notification)
    {
        return _generations.InterruptAsync(notification.DomainEvent.AgentRunId);
    }

    public Task HandleAsync(PlanGenerationFailedNotification notification)
    {
        return _generations.InterruptAsync(notification.DomainEvent.AgentRunId);
    }
}

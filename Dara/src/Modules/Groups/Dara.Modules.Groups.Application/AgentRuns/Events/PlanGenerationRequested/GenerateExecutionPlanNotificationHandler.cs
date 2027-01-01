using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.PlanGenerationRequested;

// runs in the outbox loop after the run is saved, so the command that sends the prompt never waits for the model
internal class GenerateExecutionPlanNotificationHandler : IDomainEventNotificationHandler<PlanGenerationRequestedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public GenerateExecutionPlanNotificationHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(PlanGenerationRequestedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        await _commandScheduler.EnqueueAsync(new GenerateExecutionPlanCommand(domainEvent.AgentRunId.Value, domainEvent.AgentOwnerId.Value));
    }
}

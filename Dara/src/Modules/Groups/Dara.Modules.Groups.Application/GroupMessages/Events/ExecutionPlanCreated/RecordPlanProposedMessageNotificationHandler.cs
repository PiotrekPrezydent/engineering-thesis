using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Events.ExecutionPlanCreated;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.ExecutionPlanCreated;

// the plan waits for its author; the agent is named by the provider and the model the run froze
internal class RecordPlanProposedMessageNotificationHandler : IDomainEventNotificationHandler<ExecutionPlanCreatedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordPlanProposedMessageNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ExecutionPlanCreatedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var runId = domainEvent.AgentRunId;
        var configuration = await _readModel.Query<AgentRun>().Where(r => r.Id == runId).Select(r => r.Configuration).SingleAsync();

        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Agent, new AgentAuthor(configuration.ProviderName, configuration.ModelName), new PlanProposed(runId)));
    }
}

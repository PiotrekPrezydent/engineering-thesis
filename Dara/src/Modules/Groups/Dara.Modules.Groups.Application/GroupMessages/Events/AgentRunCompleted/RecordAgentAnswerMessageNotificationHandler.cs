using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.Events.AgentRunEnded;
using Dara.Modules.Groups.Application.GroupMessages.InternalCommands.RecordGroupMessage;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Events.AgentRunCompleted;

// the model answered with text, without a plan; a run with a plan ends with RunEnded instead
internal class RecordAgentAnswerMessageNotificationHandler : IDomainEventNotificationHandler<AgentRunCompletedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public RecordAgentAnswerMessageNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(AgentRunCompletedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.Answer is null)
            return;

        var runId = domainEvent.AgentRunId;
        var configuration = await _readModel.Query<AgentRun>().Where(r => r.Id == runId).Select(r => r.Configuration).SingleAsync();

        await _commandScheduler.EnqueueAsync(new RecordGroupMessageCommand(notification.NotificationId, domainEvent.GroupId.Value,
            MessageChannel.Agent, new AgentAuthor(configuration.ProviderName, configuration.ModelName), new TextContent(domainEvent.Answer)));
    }
}

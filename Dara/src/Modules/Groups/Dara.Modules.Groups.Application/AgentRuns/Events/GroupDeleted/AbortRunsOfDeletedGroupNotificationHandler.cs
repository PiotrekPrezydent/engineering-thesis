using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Commands.AbortAgentRun;
using Dara.Modules.Groups.Application.Groups.Events.GroupDeleted;
using Dara.Modules.Groups.Domain.AgentRuns;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.GroupDeleted;

// one transaction changes one aggregate, so every run of the group still in progress gets its own command
public class AbortRunsOfDeletedGroupNotificationHandler : IDomainEventNotificationHandler<GroupDeletedNotification>
{
    private const string Reason = "the group was deleted";

    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public AbortRunsOfDeletedGroupNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(GroupDeletedNotification notification)
    {
        var groupId = notification.DomainEvent.GroupId;
        var runIds = await _readModel.Query<AgentRun>()
            .Where(r => r.GroupId == groupId && r.EndedAt == null)
            .Select(r => r.Id)
            .ToListAsync();

        foreach (var runId in runIds)
            await _commandScheduler.EnqueueAsync(new AbortAgentRunCommand(runId.Value, Reason));
    }
}

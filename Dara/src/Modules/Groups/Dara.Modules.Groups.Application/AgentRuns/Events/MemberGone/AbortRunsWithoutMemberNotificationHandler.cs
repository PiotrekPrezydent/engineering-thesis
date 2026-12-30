using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortRunWithoutMembers;
using Dara.Modules.Groups.Application.Groups.Events.MemberLeftGroup;
using Dara.Modules.Groups.Application.Groups.Events.MemberRemovedFromGroup;
using Dara.Modules.Groups.Application.Members.Events.MemberRevoked;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Events.MemberGone;

// a command for each run in progress, the run itself knows whether it still needs the member
internal class AbortRunsWithoutMemberNotificationHandler :
    IDomainEventNotificationHandler<MemberLeftGroupNotification>,
    IDomainEventNotificationHandler<MemberRemovedFromGroupNotification>,
    IDomainEventNotificationHandler<MemberRevokedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public AbortRunsWithoutMemberNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public Task HandleAsync(MemberLeftGroupNotification notification) => QueueAsync(_readModel.Query<Group>().Where(g => g.Id == notification.DomainEvent.GroupId));

    public Task HandleAsync(MemberRemovedFromGroupNotification notification) => QueueAsync(_readModel.Query<Group>().Where(g => g.Id == notification.DomainEvent.GroupId));

    // a revoked client stays in all its groups
    public Task HandleAsync(MemberRevokedNotification notification) => QueueAsync(_readModel.Query<Group>().Where(g => g.MemberIds.Contains(notification.DomainEvent.MemberId)));

    private async Task QueueAsync(IQueryable<Group> groups)
    {
        var runIds = await _readModel.Query<AgentRun>()
            .Where(r => r.EndedAt == null && groups.Any(g => g.Id == r.GroupId))
            .Select(r => r.Id)
            .ToListAsync();

        foreach (var runId in runIds)
            await _commandScheduler.EnqueueAsync(new AbortRunWithoutMembersCommand(runId.Value));
    }
}

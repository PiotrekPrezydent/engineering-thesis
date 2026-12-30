using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.Groups.InternalCommands.HandOverGroup;
using Dara.Modules.Groups.Application.Members.Events.MemberRevoked;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.Events.MemberRevoked;

// a command for each group, a group changes in its own transaction
internal class HandOverGroupsNotificationHandler : IDomainEventNotificationHandler<MemberRevokedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public HandOverGroupsNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(MemberRevokedNotification notification)
    {
        var (memberId, successorId) = (notification.DomainEvent.MemberId, notification.DomainEvent.SuccessorId);
        var groupIds = await _readModel.Query<Group>()
            .Where(g => g.OwnerId == memberId && g.DeletedAt == null)
            .Select(g => g.Id)
            .ToListAsync();

        foreach (var groupId in groupIds)
            await _commandScheduler.EnqueueAsync(new HandOverGroupCommand(groupId.Value, memberId.Value, successorId.Value));
    }
}

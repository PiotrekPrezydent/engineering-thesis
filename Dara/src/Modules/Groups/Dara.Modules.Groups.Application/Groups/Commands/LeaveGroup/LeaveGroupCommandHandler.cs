using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;

// the owner leaves only as the last member, the group goes with it
internal class LeaveGroupCommandHandler : ICommandHandler<LeaveGroupCommand>
{
    private readonly IGroupRepository _groups;
    private readonly TimeProvider _timeProvider;

    public LeaveGroupCommandHandler(IGroupRepository groups, TimeProvider timeProvider)
    {
        _groups = groups;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(LeaveGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.Leave(new MemberId(command.MemberId), _timeProvider.GetUtcNow().UtcDateTime);
    }
}

using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;

// the owner leaves only as the last member, the group goes with it
public class LeaveGroupCommandHandler : ICommandHandler<LeaveGroupCommand>
{
    private readonly IGroupRepository _groups;

    public LeaveGroupCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task HandleAsync(LeaveGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.Leave(new MemberId(command.MemberId));
    }
}

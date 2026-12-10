using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;

// the old code stops working, the new one replaces it whole; who may do it is the permission regenerate_group_join_code
public class RegenerateJoinCodeCommandHandler : ICommandHandler<RegenerateJoinCodeCommand, JoinCode>
{
    private readonly IGroupRepository _groups;

    public RegenerateJoinCodeCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task<JoinCode> HandleAsync(RegenerateJoinCodeCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.RegenerateJoinCode(command.ExpiresAt);
        return group.JoinCode;
    }
}

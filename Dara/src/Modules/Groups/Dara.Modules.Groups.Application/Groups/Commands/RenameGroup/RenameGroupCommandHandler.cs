using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;

// who may rename the group is the permission rename_group, checked before the command
internal class RenameGroupCommandHandler : ICommandHandler<RenameGroupCommand>
{
    private readonly IGroupRepository _groups;

    public RenameGroupCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task HandleAsync(RenameGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.Rename(command.Name);
    }
}

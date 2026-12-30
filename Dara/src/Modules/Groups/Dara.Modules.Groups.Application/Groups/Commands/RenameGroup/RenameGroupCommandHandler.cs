using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;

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
        group.Rename(new MemberId(command.EditorId), command.Name);
    }
}

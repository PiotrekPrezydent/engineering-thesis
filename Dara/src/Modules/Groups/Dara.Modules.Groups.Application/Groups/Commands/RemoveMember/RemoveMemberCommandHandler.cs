using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;

// who may remove is the permission remove_group_member, checked before the command; the owner cannot be removed
internal class RemoveMemberCommandHandler : ICommandHandler<RemoveMemberCommand>
{
    private readonly IGroupRepository _groups;

    public RemoveMemberCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task HandleAsync(RemoveMemberCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        group.RemoveMember(new MemberId(command.MemberId));
    }
}

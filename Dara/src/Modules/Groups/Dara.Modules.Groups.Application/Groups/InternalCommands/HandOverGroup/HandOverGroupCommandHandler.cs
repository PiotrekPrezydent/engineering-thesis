using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.InternalCommands.HandOverGroup;

// a successor that did not come from identity yet is an error, the queue tries again
internal class HandOverGroupCommandHandler : ICommandHandler<HandOverGroupCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;

    public HandOverGroupCommandHandler(IGroupRepository groups, IMemberRepository members)
    {
        _groups = groups;
        _members = members;
    }

    public async Task HandleAsync(HandOverGroupCommand command)
    {
        // deleted since then, nobody has to own it
        var group = await _groups.FindByIdAsync(new GroupId(command.GroupId));
        if (group is null)
            return;

        var successor = await _members.GetRegisteredAsync(new MemberId(command.SuccessorId));
        group.HandOver(new MemberId(command.RevokedOwnerId), successor);
    }
}

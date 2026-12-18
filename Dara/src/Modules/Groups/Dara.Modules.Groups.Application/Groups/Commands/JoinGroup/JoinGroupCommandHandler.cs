using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;

// the group checks the code, a second join and a revoked client
public class JoinGroupCommandHandler : ICommandHandler<JoinGroupCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;

    public JoinGroupCommandHandler(IGroupRepository groups, IMemberRepository members)
    {
        _groups = groups;
        _members = members;
    }

    public async Task HandleAsync(JoinGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        var member = await _members.GetRegisteredAsync(new MemberId(command.MemberId));

        group.Join(member, command.JoinCode);
    }
}

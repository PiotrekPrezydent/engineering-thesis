using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;

// the group checks the code, a second join and a revoked client
internal class JoinGroupCommandHandler : ICommandHandler<JoinGroupCommand>
{
    private readonly IGroupRepository _groups;
    private readonly IMemberRepository _members;
    private readonly TimeProvider _timeProvider;

    public JoinGroupCommandHandler(IGroupRepository groups, IMemberRepository members, TimeProvider timeProvider)
    {
        _groups = groups;
        _members = members;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(JoinGroupCommand command)
    {
        var group = await _groups.GetByIdAsync(new GroupId(command.GroupId));
        var member = await _members.GetRegisteredAsync(new MemberId(command.MemberId));

        group.Join(member, command.JoinCode, _timeProvider.GetUtcNow().UtcDateTime);
    }
}

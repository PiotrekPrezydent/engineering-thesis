using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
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
        var member = await GetRegisteredAsync(new MemberId(command.MemberId));

        group.Join(member, command.JoinCode);
    }

    // a client registered a moment ago may not be a member yet, the http command does not make a pending one
    private async Task<Member> GetRegisteredAsync(MemberId memberId)
    {
        Member member;
        try
        {
            member = await _members.GetByIdAsync(memberId);
        }
        catch (EntityNotFoundException)
        {
            throw new MemberNotYetRegisteredException(memberId.Value);
        }

        return member.IsRegistered ? member : throw new MemberNotYetRegisteredException(memberId.Value);
    }
}

using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.MarkMemberRevoked;

// the member stays in its groups as history, its tools are gone from future runs
internal class MarkMemberRevokedCommandHandler : ICommandHandler<MarkMemberRevokedCommand>
{
    private readonly IMemberRepository _members;

    public MarkMemberRevokedCommandHandler(IMemberRepository members)
    {
        _members = members;
    }

    public async Task HandleAsync(MarkMemberRevokedCommand command)
    {
        var member = await _members.GetOrAddPendingAsync(new MemberId(command.MemberId));
        member.MarkRevoked(new MemberId(command.SuccessorId));
    }
}

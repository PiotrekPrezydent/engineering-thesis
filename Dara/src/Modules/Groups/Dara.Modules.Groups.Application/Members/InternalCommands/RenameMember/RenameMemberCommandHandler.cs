using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.RenameMember;

// the name may come before the client itself, and an older one after a newer one changes nothing
internal class RenameMemberCommandHandler : ICommandHandler<RenameMemberCommand>
{
    private readonly IMemberRepository _members;

    public RenameMemberCommandHandler(IMemberRepository members)
    {
        _members = members;
    }

    public async Task HandleAsync(RenameMemberCommand command)
    {
        var member = await _members.GetOrAddPendingAsync(new MemberId(command.MemberId));
        member.Rename(command.SourceSequence, command.Name);
    }
}

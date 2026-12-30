using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;

// tools or a name may have come before the client, then the pending member gets its data; a repeat changes nothing
internal class CreateMemberCommandHandler : ICommandHandler<CreateMemberCommand>
{
    private readonly IMemberRepository _members;

    public CreateMemberCommandHandler(IMemberRepository members)
    {
        _members = members;
    }

    public async Task HandleAsync(CreateMemberCommand command)
    {
        // the texts of identity are the names of the enum
        if (!Enum.TryParse<ClientKind>(command.Kind, out var kind) || !Enum.IsDefined(kind))
            throw new PermanentFailureException($"Unknown kind of client {command.Kind}");

        var member = await _members.GetOrAddPendingAsync(new MemberId(command.MemberId));
        member.Register(new UserId(command.UserId), kind, command.Name);
    }
}

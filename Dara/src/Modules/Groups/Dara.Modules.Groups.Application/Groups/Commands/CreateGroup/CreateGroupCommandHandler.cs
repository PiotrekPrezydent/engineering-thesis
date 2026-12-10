using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;

public class CreateGroupCommandHandler : ICommandHandler<CreateGroupCommand, CreateGroupResult>
{
    private readonly IGroupRepository _groups;

    public CreateGroupCommandHandler(IGroupRepository groups)
    {
        _groups = groups;
    }

    public async Task<CreateGroupResult> HandleAsync(CreateGroupCommand command)
    {
        var group = Group.Create(new MemberId(command.OwnerId), command.Name);
        await _groups.AddAsync(group);
        return new CreateGroupResult(group.Id.Value, group.JoinCode.Value);
    }
}

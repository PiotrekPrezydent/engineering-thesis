using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.Groups.JoinToGroup;

public class JoinToGroupCommandHandler : ICommandHandler<JoinToGroupCommand>
{
    private readonly IGroupRepository _groupRepository;
    
    public JoinToGroupCommandHandler(IGroupRepository groupRepository)
    {
        _groupRepository = groupRepository;
    }
    
    public async Task HandleAsync(JoinToGroupCommand command)
    {
        var group = await _groupRepository.GetByIdAsync(new GroupId(command.GroupId));
        group.JoinMemberToGroup(new (command.MemberId), command.JoinCode);
    }
}
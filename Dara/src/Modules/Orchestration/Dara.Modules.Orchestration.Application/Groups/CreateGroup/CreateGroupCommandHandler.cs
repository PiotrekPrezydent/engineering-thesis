using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.Groups.CreateGroup;

public class CreateGroupCommandHandler : ICommandHandler<CreateGroupCommand>
{
    private readonly IGroupRepository _repository;

    public CreateGroupCommandHandler(IGroupRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(CreateGroupCommand command)
    {
        var group = Group.CreateDefault(new GroupId(command.GroupId), command.GroupName, new ParticipantId(command.OwnerId));
        await _repository.AddAsync(group);
    }
}
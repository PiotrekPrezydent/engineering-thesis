using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.Groups.AddParticipantToGroup;

public class AddParticipantToGroupCommandHandler : ICommandHandler<AddParticipantToGroupCommand>
{
    private readonly IGroupRepository _repository;

    public AddParticipantToGroupCommandHandler(IGroupRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(AddParticipantToGroupCommand command)
    {
        var group = await _repository.GetByIdAsync(new(command.GroupId));
        group.AddParticipant(new ParticipantId(command.ParticipantId));
    }
}
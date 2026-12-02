using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.Groups.EditClientModelName;

public class EditClientModelNameCommandHandler : ICommandHandler<EditClientModelNameCommand>
{
    private readonly IGroupRepository _repository;

    public EditClientModelNameCommandHandler(IGroupRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(EditClientModelNameCommand command)
    {
        var group = await _repository.GetByIdAsync(new GroupId(command.GroupId));
        group.EditClientModelName(new ParticipantId(command.RequesterId), command.ClientModelName);
    }
}
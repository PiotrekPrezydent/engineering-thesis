using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Orchestration.Domain.Groups;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.Groups.EditApiKey;

public class EditApiKeyCommandHandler : ICommandHandler<EditApiKeyCommand>
{
    private readonly IGroupRepository _repository;

    public EditApiKeyCommandHandler(IGroupRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(EditApiKeyCommand command)
    {
        var group = await _repository.GetByIdAsync(new GroupId(command.GroupId));
        group.EditApiKey(new ParticipantId(command.RequesterId), command.ApiKey);
    }
}
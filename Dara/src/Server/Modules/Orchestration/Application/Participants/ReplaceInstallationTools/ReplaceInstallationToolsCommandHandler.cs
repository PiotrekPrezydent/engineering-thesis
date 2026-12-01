using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;

// a state not newer than the applied one changes nothing, an empty list removes the tools of this installation only
public class ReplaceInstallationToolsCommandHandler : ICommandHandler<ReplaceInstallationToolsCommand>
{
    private readonly IParticipantRepository _repository;

    public ReplaceInstallationToolsCommandHandler(IParticipantRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(ReplaceInstallationToolsCommand command)
    {
        var participant = await GetOrCreateParticipantAsync(new ParticipantId(command.ParticipantId));
        var installationId = new InstallationId(command.InstallationId);

        var tools = command.Tools.Select(t => ToolDtoMapper.ToTool(t, installationId)).ToList();
        participant.ReplaceInstallationTools(installationId, command.Version, tools);
    }

    // a client can install plugins before the event of the new client reaches this module
    private async Task<Participant> GetOrCreateParticipantAsync(ParticipantId participantId)
    {
        var participant = await _repository.FindByIdAsync(participantId);
        if (participant is not null)
            return participant;

        participant = Participant.CreateDefault(participantId);
        await _repository.AddAsync(participant);
        return participant;
    }
}

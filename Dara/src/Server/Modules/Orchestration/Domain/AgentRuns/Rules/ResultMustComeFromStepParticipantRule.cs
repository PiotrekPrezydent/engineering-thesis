using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;

// only the client the step was sent to answers for it
public class ResultMustComeFromStepParticipantRule : IBuisnessRule
{
    private readonly ParticipantId _stepParticipantId;
    private readonly ParticipantId _clientId;

    public ResultMustComeFromStepParticipantRule(ParticipantId stepParticipantId, ParticipantId clientId)
    {
        _stepParticipantId = stepParticipantId;
        _clientId = clientId;
    }

    public string Message => "The step was sent to another client";

    public bool IsBroken()
    {
        return _stepParticipantId != _clientId;
    }
}

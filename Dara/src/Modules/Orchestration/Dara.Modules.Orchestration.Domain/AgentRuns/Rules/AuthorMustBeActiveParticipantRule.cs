using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Rules;

// the snapshots leave revoked clients out, so a revoked author cannot start a run
public class AuthorMustBeActiveParticipantRule : IBuisnessRule
{
    private readonly IReadOnlyList<ParticipantSnapshot> _participants;
    private readonly ParticipantId _authorId;

    public AuthorMustBeActiveParticipantRule(IReadOnlyList<ParticipantSnapshot> participants, ParticipantId authorId)
    {
        _participants = participants;
        _authorId = authorId;
    }

    public string Message => "The author of the prompt is not an active participant";

    public bool IsBroken()
    {
        return _participants.All(p => p.ParticipantId != _authorId);
    }
}

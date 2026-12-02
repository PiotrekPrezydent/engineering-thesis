using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Domain.AgentRuns.Rules;

// the author approves or rejects the whole plan and is the only one who can stop it
public class OnlyAuthorCanDecideAboutPlanRule : IBuisnessRule
{
    private readonly ParticipantId _authorId;
    private readonly ParticipantId _deciderId;

    public OnlyAuthorCanDecideAboutPlanRule(ParticipantId authorId, ParticipantId deciderId)
    {
        _authorId = authorId;
        _deciderId = deciderId;
    }

    public string Message => "Only the author of the prompt can approve, reject or cancel its plan";

    public bool IsBroken()
    {
        return _authorId != _deciderId;
    }
}

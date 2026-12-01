using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.Groups.Rules;

public class AuthorMustBeGroupParticipantRule : IBuisnessRule
{
    private readonly GroupSnapshot _group;
    private readonly ParticipantId _authorId;

    public AuthorMustBeGroupParticipantRule(GroupSnapshot group, ParticipantId authorId)
    {
        _group = group;
        _authorId = authorId;
    }

    public string Message => "Only a participant of the group can start an agent run in it";

    public bool IsBroken()
    {
        return !_group.ParticipantIds.Contains(_authorId);
    }
}

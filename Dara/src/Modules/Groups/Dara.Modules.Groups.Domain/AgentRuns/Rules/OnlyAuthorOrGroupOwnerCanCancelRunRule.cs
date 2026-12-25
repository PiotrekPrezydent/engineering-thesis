using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// the author asked for the run, the owner of the group pays for it
public class OnlyAuthorOrGroupOwnerCanCancelRunRule : IBusinessRule
{
    private readonly MemberId _authorId;
    private readonly MemberId _groupOwnerId;
    private readonly MemberId _requesterId;

    public OnlyAuthorOrGroupOwnerCanCancelRunRule(MemberId authorId, MemberId groupOwnerId, MemberId requesterId)
    {
        _authorId = authorId;
        _groupOwnerId = groupOwnerId;
        _requesterId = requesterId;
    }

    public string Message => "Only the author of the prompt or the owner of the group can cancel the run";

    public bool IsBroken()
    {
        return _requesterId != _authorId && _requesterId != _groupOwnerId;
    }
}

using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// only the author approves or rejects the whole plan
public class OnlyAuthorCanDecideAboutPlanRule : IBusinessRule
{
    private readonly MemberId _authorId;
    private readonly MemberId _deciderId;

    public OnlyAuthorCanDecideAboutPlanRule(MemberId authorId, MemberId deciderId)
    {
        _authorId = authorId;
        _deciderId = deciderId;
    }

    public string Message => "Only the author of the prompt can approve or reject its plan";

    public bool IsBroken()
    {
        return _authorId != _deciderId;
    }
}

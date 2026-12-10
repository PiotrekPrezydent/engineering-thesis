using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Rules;

// the author approves or rejects the whole plan and is the only one who can stop it
public class OnlyAuthorCanDecideAboutPlanRule : IBusinessRule
{
    private readonly MemberId _authorId;
    private readonly MemberId _deciderId;

    public OnlyAuthorCanDecideAboutPlanRule(MemberId authorId, MemberId deciderId)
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

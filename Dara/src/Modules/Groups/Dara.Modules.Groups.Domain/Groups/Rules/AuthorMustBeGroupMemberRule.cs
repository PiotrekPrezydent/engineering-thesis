using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the run uses the tools of the members and the key of the owner
public class AuthorMustBeGroupMemberRule : IBusinessRule
{
    private readonly IReadOnlyList<MemberId> _memberIds;
    private readonly MemberId _authorId;

    public AuthorMustBeGroupMemberRule(IReadOnlyList<MemberId> memberIds, MemberId authorId)
    {
        _memberIds = memberIds;
        _authorId = authorId;
    }

    public string Message => "Only a member of the group can start an agent run in it";

    public bool IsBroken()
    {
        return !_memberIds.Contains(_authorId);
    }
}

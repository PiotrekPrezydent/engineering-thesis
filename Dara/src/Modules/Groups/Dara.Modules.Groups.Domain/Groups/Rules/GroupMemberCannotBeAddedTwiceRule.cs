using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// a member joins once
public class GroupMemberCannotBeAddedTwiceRule : IBusinessRule
{
    private readonly IReadOnlyList<MemberId> _memberIds;
    private readonly MemberId _memberId;

    public GroupMemberCannotBeAddedTwiceRule(IReadOnlyList<MemberId> memberIds, MemberId memberId)
    {
        _memberIds = memberIds;
        _memberId = memberId;
    }

    public string Message => "The client is already a member of the group";

    public bool IsBroken()
    {
        return _memberIds.Contains(_memberId);
    }
}

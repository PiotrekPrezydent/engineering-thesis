using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// only a member can leave or be removed
public class NonActualMemberCannotLeaveGroupRule : IBusinessRule
{
    private readonly IReadOnlyList<MemberId> _memberIds;
    private readonly MemberId _memberId;

    public NonActualMemberCannotLeaveGroupRule(IReadOnlyList<MemberId> memberIds, MemberId memberId)
    {
        _memberIds = memberIds;
        _memberId = memberId;
    }

    public string Message => "The client is not a member of the group";

    public bool IsBroken()
    {
        return !_memberIds.Contains(_memberId);
    }
}

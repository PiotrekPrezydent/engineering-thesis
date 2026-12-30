using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// a group never stays without its owner; the owner can delete it
public class OwnerCannotLeaveNonEmptyGroupRule : IBusinessRule
{
    private readonly MemberId _ownerId;
    private readonly IReadOnlyList<MemberId> _memberIds;
    private readonly MemberId _memberId;

    public OwnerCannotLeaveNonEmptyGroupRule(MemberId ownerId, IReadOnlyList<MemberId> memberIds, MemberId memberId)
    {
        _ownerId = ownerId;
        _memberIds = memberIds;
        _memberId = memberId;
    }

    public string Message => "The owner cannot leave a group that has other members";

    public bool IsBroken()
    {
        return _memberId == _ownerId && _memberIds.Any(id => id != _ownerId);
    }
}

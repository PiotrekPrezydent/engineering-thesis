using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the owner leaves or deletes the group instead
public class OwnerCannotBeRemovedRule : IBusinessRule
{
    private readonly MemberId _ownerId;
    private readonly MemberId _memberId;

    public OwnerCannotBeRemovedRule(MemberId ownerId, MemberId memberId)
    {
        _ownerId = ownerId;
        _memberId = memberId;
    }

    public string Message => "The owner cannot be removed from the group";

    public bool IsBroken()
    {
        return _memberId == _ownerId;
    }
}

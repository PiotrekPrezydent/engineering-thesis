using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the host checks a permission first, but it comes from the relations, which follow a change of the owner with a delay
public class OnlyGroupOwnerCanManageGroupRule : IBusinessRule
{
    private readonly MemberId _ownerId;
    private readonly MemberId _editorId;

    public OnlyGroupOwnerCanManageGroupRule(MemberId ownerId, MemberId editorId)
    {
        _ownerId = ownerId;
        _editorId = editorId;
    }

    public string Message => "Only the group owner can change the group";

    public bool IsBroken()
    {
        return _ownerId != _editorId;
    }
}

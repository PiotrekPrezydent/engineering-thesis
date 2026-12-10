using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the choice decides whose key and tokens the group uses, so the domain keeps it next to the permission
public class OnlyGroupOwnerCanChooseAgentRule : IBusinessRule
{
    private readonly MemberId _ownerId;
    private readonly MemberId _editorId;

    public OnlyGroupOwnerCanChooseAgentRule(MemberId ownerId, MemberId editorId)
    {
        _ownerId = ownerId;
        _editorId = editorId;
    }

    public string Message => "Only the group owner can choose the agent of the group";

    public bool IsBroken()
    {
        return _ownerId != _editorId;
    }
}

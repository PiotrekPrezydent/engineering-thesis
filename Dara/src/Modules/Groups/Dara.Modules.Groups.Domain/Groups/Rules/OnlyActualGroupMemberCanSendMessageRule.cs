using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// who left or was removed writes no more
public class OnlyActualGroupMemberCanSendMessageRule : IBusinessRule
{
    private readonly IReadOnlyList<MemberId> _memberIds;
    private readonly MemberId _authorId;

    public OnlyActualGroupMemberCanSendMessageRule(IReadOnlyList<MemberId> memberIds, MemberId authorId)
    {
        _memberIds = memberIds;
        _authorId = authorId;
    }

    public string Message => "Only a member of the group can send messages to it";

    public bool IsBroken()
    {
        return !_memberIds.Contains(_authorId);
    }
}

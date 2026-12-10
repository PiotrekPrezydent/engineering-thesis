using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

public class OnlyActualGroupMemberCanSendMessageRule : IBusinessRule
{
    private readonly IReadOnlyList<GroupMember> _members;
    private readonly MemberId _memberId;
    
    public OnlyActualGroupMemberCanSendMessageRule(IReadOnlyList<GroupMember> members, MemberId memberId)
    {
        _members = members;
        _memberId = memberId;
    }

    public string Message => "Only actual group member can send message";
    public bool IsBroken()
    {
        return _members.All(e=>e.MemberId != _memberId);
    }
}
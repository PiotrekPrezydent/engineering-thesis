using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

public class RevokedMemberCannotJoinRule : IBusinessRule
{
    private readonly Member _member;

    public RevokedMemberCannotJoinRule(Member member)
    {
        _member = member;
    }

    public string Message => "A revoked client cannot create or join a group";

    public bool IsBroken()
    {
        return _member.IsRevoked;
    }
}

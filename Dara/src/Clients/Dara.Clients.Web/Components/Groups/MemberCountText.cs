using Dara.Contracts.Groups.Responses;

namespace Dara.Clients.Web.Components.Groups;

// "2 members" or "1 member, 1 revoked": a revoked client stays in its groups as history, but it does nothing there
public static class MemberCountText
{
    public static string Of(IReadOnlyCollection<GroupMemberResponse> members)
    {
        var revoked = members.Count(m => m.IsRevoked);
        var active = members.Count - revoked;
        var text = active == 1 ? "1 member" : $"{active} members";
        return revoked == 0 ? text : $"{text}, {revoked} revoked";
    }
}

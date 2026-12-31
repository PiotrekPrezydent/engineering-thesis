using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members;

public static class MemberRepositoryExtensions
{
    // a client registered a moment ago may not be a member yet, an http command does not make a pending one
    public static async Task<Member> GetRegisteredAsync(this IMemberRepository members, MemberId memberId)
    {
        var member = await members.FindByIdAsync(memberId);
        return member is { IsRegistered: true } ? member : throw new MemberNotYetRegisteredException(memberId.Value);
    }
}

using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Application.Members;

public static class MemberRepositoryExtensions
{
    // a client registered a moment ago may not be a member yet, an http command does not make a pending one
    public static async Task<Member> GetRegisteredAsync(this IMemberRepository members, MemberId memberId)
    {
        Member member;
        try
        {
            member = await members.GetByIdAsync(memberId);
        }
        catch (EntityNotFoundException)
        {
            throw new MemberNotYetRegisteredException(memberId.Value);
        }

        return member.IsRegistered ? member : throw new MemberNotYetRegisteredException(memberId.Value);
    }
}

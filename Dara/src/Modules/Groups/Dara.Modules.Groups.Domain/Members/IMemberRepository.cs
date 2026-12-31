namespace Dara.Modules.Groups.Domain.Members;

public interface IMemberRepository : IRepository
{
    Task AddAsync(Member member);

    // with the tools of its installations
    Task<Member> GetByIdAsync(MemberId memberId);
    Task<Member?> FindByIdAsync(MemberId memberId);

    // events of identity and plugins come in any order, the first one creates the member
    Task<Member> GetOrAddPendingAsync(MemberId memberId);
}

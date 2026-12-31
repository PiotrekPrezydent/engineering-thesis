using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.Members;

internal class MemberRepository : IMemberRepository
{
    private readonly GroupsContext _context;

    public MemberRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Member member)
    {
        await _context.Members.AddAsync(member);
    }

    public async Task<Member> GetByIdAsync(MemberId memberId)
    {
        return await FindByIdAsync(memberId) ?? throw new EntityNotFoundException("Member", memberId);
    }

    // a member added earlier in the same unit of work is not in the database yet
    public async Task<Member> GetOrAddPendingAsync(MemberId memberId)
    {
        var member = _context.Members.Local.FirstOrDefault(m => m.Id == memberId) ?? await FindByIdAsync(memberId);
        if (member is not null)
            return member;

        member = Member.CreatePending(memberId);
        await AddAsync(member);
        return member;
    }

    public async Task<Member?> FindByIdAsync(MemberId memberId)
    {
        return await _context.Members.Include(m => m.Installations).SingleOrDefaultAsync(m => m.Id == memberId);
    }
}

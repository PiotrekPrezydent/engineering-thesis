using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.MemberToolCalls;

internal class MemberToolCallRepository : IMemberToolCallRepository
{
    private readonly GroupsContext _context;

    public MemberToolCallRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(MemberToolCall toolCall)
    {
        await _context.MemberToolCalls.AddAsync(toolCall);
    }

    public async Task<MemberToolCall> GetByIdAsync(MemberToolCallId toolCallId)
    {
        return await _context.MemberToolCalls.SingleOrDefaultAsync(c => c.Id == toolCallId)
               ?? throw new EntityNotFoundException("MemberToolCall", toolCallId);
    }
}

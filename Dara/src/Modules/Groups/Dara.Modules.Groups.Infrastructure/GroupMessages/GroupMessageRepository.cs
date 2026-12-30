using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.GroupMessages;

internal class GroupMessageRepository : IGroupMessageRepository
{
    private readonly GroupsContext _context;

    public GroupMessageRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(GroupMessage groupMessage)
    {
        await _context.GroupMessages.AddAsync(groupMessage);
    }

    public async Task<bool> ExistsAsync(GroupMessageId groupMessageId)
    {
        return await _context.GroupMessages.AnyAsync(m => m.Id == groupMessageId);
    }
}

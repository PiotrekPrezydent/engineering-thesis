using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Groups.Domain.GroupMessages;
using Dara.Server.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Groups.Infrastructure.GroupMessages;

public class GroupMessageRepository : IGroupMessageRepository
{
    private GroupsContext _context;

    public GroupMessageRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(GroupMessage groupMessage)
    {
        await _context.GroupMessages.AddAsync(groupMessage);
    }

    public async Task<GroupMessage> GetByIdAsync(GroupMessageId groupMessageId)
    {
        return await _context.GroupMessages.FirstOrDefaultAsync(e=>e.Id == groupMessageId) ?? throw new EntityNotFoundException("GroupMessage", groupMessageId);
    }

    public async Task<IReadOnlyList<GroupMessage>> GetLatestAsync(GroupId groupId, int count)
    {
        var newest = await _context.GroupMessages
            .AsNoTracking()
            .Where(e => e.GroupId == groupId)
            .OrderByDescending(e => e.SentAt)
            .Take(count)
            .ToListAsync();
        newest.Reverse();
        return newest;
    }
}
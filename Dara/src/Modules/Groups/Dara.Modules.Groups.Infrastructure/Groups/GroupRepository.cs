using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.Groups;

internal class GroupRepository : IGroupRepository
{
    private readonly GroupsContext _context;

    public GroupRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Group group)
    {
        await _context.Groups.AddAsync(group);
    }

    // the domain has no rule for a deleted group, for commands it does not exist
    public async Task<Group> GetByIdAsync(GroupId groupId)
    {
        return await FindByIdAsync(groupId) ?? throw new EntityNotFoundException("Group", groupId);
    }

    public async Task<Group?> FindByIdAsync(GroupId groupId)
    {
        return await _context.Groups.SingleOrDefaultAsync(g => g.Id == groupId && g.DeletedAt == null);
    }
}

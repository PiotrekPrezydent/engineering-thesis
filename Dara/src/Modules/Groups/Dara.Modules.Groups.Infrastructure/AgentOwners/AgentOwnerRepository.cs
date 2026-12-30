using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.AgentOwners;

internal class AgentOwnerRepository : IAgentOwnerRepository
{
    private readonly GroupsContext _context;

    public AgentOwnerRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(AgentOwner agentOwner)
    {
        await _context.AgentOwners.AddAsync(agentOwner);
    }

    // the whole aggregate, in separate queries because a single one returns every pair of a key and a configuration
    public async Task<AgentOwner?> FindByIdAsync(UserId userId)
    {
        return await _context.AgentOwners
            .Include(o => o.ApiKeys)
            .Include(o => o.Configurations)
            .AsSplitQuery()
            .SingleOrDefaultAsync(o => o.Id == userId);
    }
}

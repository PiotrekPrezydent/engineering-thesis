using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns;

internal class AgentRunRepository : IAgentRunRepository
{
    private readonly GroupsContext _context;

    public AgentRunRepository(GroupsContext context)
    {
        _context = context;
    }

    public async Task AddAsync(AgentRun agentRun)
    {
        await _context.AgentRuns.AddAsync(agentRun);
    }

    // with the plan and its steps
    public async Task<AgentRun> GetByIdAsync(AgentRunId agentRunId)
    {
        return await _context.AgentRuns
                   .Include(r => r.Plan)
                   .ThenInclude(p => p!.Steps)
                   .SingleOrDefaultAsync(r => r.Id == agentRunId)
               ?? throw new EntityNotFoundException("AgentRun", agentRunId);
    }
}

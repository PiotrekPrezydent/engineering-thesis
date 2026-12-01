using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns;

public class AgentRunRepository : IAgentRunRepository
{
    private readonly OrchestrationContext _context;

    public AgentRunRepository(OrchestrationContext context)
    {
        _context = context;
    }

    private IQueryable<AgentRun> Runs => _context.AgentRuns.Include(x => x.Plan).ThenInclude(p => p!.Steps);

    public async Task AddAsync(AgentRun agentRun)
    {
        await _context.AgentRuns.AddAsync(agentRun);
    }

    public async Task<AgentRun> GetByIdAsync(AgentRunId id)
    {
        return await Runs.FirstOrDefaultAsync(x => x.Id == id) ?? throw new EntityNotFoundException("AgentRun", id);
    }

    public async Task<AgentRun?> FindByStepIdAsync(PlanStepId stepId)
    {
        return await Runs.FirstOrDefaultAsync(x => x.Plan!.Steps.Any(s => s.Id == stepId));
    }

    // a step is sent or running in few runs at a time, the client of a step is known from the frozen tools
    public async Task<IReadOnlyList<AgentRun>> GetWithStepInProgressOfAsync(ParticipantId clientId)
    {
        var runs = await Runs
            .Where(x => x.Plan!.Steps.Any(s => s.Status == PlanStepStatus.Sent || s.Status == PlanStepStatus.Running))
            .ToListAsync();

        return runs.Where(r => r.FindStepInProgressOf(clientId) is not null).ToList();
    }
}

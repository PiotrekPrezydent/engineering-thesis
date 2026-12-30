namespace Dara.Modules.Groups.Domain.AgentRuns;

public interface IAgentRunRepository : IRepository
{
    Task AddAsync(AgentRun agentRun);

    // with the plan and its steps
    Task<AgentRun> GetByIdAsync(AgentRunId agentRunId);
}

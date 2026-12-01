using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns;

public interface IAgentRunRepository : IRepository
{
    public Task AddAsync(AgentRun agentRun);

    public Task<AgentRun> GetByIdAsync(AgentRunId id);

    // the client answers with the step id only
    public Task<AgentRun?> FindByStepIdAsync(PlanStepId stepId);

    // runs whose step in progress belongs to the client, for a client that disconnected
    public Task<IReadOnlyList<AgentRun>> GetWithStepInProgressOfAsync(ParticipantId clientId);
}

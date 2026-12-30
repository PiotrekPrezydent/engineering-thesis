namespace Dara.Modules.Groups.Domain.AgentOwners;

public interface IAgentOwnerRepository : IRepository
{
    Task AddAsync(AgentOwner agentOwner);

    // with keys and configurations, null for an account that has none yet
    Task<AgentOwner?> FindByIdAsync(UserId userId);
}

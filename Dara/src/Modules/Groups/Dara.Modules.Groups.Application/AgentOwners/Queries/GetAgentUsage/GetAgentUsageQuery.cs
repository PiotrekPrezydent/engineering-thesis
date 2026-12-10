using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentUsage;

// the account that paid for the runs
public record GetAgentUsageQuery(Guid UserId) : IQuery<List<AgentUsageDto>>;

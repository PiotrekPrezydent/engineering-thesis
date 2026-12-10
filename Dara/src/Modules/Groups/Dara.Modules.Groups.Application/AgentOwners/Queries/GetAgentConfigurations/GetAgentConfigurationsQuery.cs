using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetAgentConfigurations;

// empty for an account without configurations
public record GetAgentConfigurationsQuery(Guid UserId) : IQuery<List<AgentConfigurationDto>>;

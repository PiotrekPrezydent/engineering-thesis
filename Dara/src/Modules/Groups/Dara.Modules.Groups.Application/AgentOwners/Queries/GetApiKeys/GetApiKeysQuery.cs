using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentOwners.Queries.Dtos;

namespace Dara.Modules.Groups.Application.AgentOwners.Queries.GetApiKeys;

// empty for an account without keys
public record GetApiKeysQuery(Guid UserId) : IQuery<List<ApiKeyDto>>;

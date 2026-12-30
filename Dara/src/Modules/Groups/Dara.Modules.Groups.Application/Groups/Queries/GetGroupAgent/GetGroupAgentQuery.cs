using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetGroupAgent;

// get_group_agent_settings guards the reading; null when there is no such group
public record GetGroupAgentQuery(Guid GroupId) : IQuery<GroupAgentDto?>;

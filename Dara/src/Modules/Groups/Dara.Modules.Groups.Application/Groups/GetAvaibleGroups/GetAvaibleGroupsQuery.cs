using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Groups.Application.Groups.GetAvaibleGroups;

public record GetAvaibleGroupsQuery() : IQuery<List<AvaibleGroupDto>>;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetGroup;

// get_group guards the reading; the member only fills the fields about the caller; null when there is no such group
public record GetGroupQuery(Guid GroupId, Guid MemberId) : IQuery<GroupDto?>;

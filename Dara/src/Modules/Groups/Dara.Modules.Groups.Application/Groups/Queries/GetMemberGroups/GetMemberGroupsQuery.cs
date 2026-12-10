using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetMemberGroups;

// the groups of the client of the request, the module knows the membership itself
public record GetMemberGroupsQuery(Guid MemberId) : IQuery<List<MemberGroupDto>>;

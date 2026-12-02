using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Groups.Application.Groups.GetMemberGroups;

public record GetMemberGroupsQuery(Guid MemberId) : IQuery<List<MemberGroupDto>>;

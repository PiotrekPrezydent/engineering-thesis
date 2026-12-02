using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Groups.Application.Groups.GetMemberGroups;

public record GetMemberGroupsQuery(Guid MemberId) : IQuery<List<MemberGroupDto>>;

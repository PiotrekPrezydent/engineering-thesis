using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Groups.Application.Groups.GetMemberGroupDetails;

public record GetMemberGroupDetailsQuery(Guid GroupId, Guid MemberId) : IQuery<MemberGroupDetailsDto>;

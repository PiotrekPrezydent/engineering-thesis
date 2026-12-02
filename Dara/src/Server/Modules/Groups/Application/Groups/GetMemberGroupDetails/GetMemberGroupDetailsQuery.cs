using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Groups.Application.Groups.GetMemberGroupDetails;

public record GetMemberGroupDetailsQuery(Guid GroupId, Guid MemberId) : IQuery<MemberGroupDetailsDto>;

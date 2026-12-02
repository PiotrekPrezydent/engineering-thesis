using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Groups.Application.Groups.GetGroupDetails;

public record GetGroupDetailsQuery(Guid GroupId) : IQuery<GroupDetailsDto>;
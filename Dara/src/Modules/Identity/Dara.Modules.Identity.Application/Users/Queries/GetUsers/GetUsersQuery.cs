using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;

namespace Dara.Modules.Identity.Application.Users.Queries.GetUsers;

// the host gives the ids of the accounts the caller may see; unknown ids are skipped
public record GetUsersQuery(IReadOnlyCollection<Guid> Ids) : IQuery<List<UserSummaryDto>>;
